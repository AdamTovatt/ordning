using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ByteShelfClient;
using ByteShelfClient.InMemory;
using EasyReasy.Auth;
using Microsoft.Extensions.DependencyInjection;
using Ordning.Server.Auth;
using Ordning.Server.Items;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Services;
using Ordning.Server.Tests.Photos;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// The photo endpoints through the server's pipeline, on a shelf in memory: who may set and remove a photo, a real
    /// multipart upload, and the photo URLs it answers with, which need no token.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ItemPhotoEndpointsTests : WebHostTestBase
    {
        private InMemoryByteShelfClient ByteShelf { get; } = new InMemoryByteShelfClient();

        /// <inheritdoc />
        public override async Task InitializeAsync()
        {
            await ByteShelf.CreateShelfAsync(TestPhotoSettings.ByteShelf.Shelf);
            await base.InitializeAsync();
        }

        /// <inheritdoc />
        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.AddSingleton<IShelfClient>(_ => ByteShelf.Shelf(TestPhotoSettings.ByteShelf.Shelf));
        }

        [Theory]
        [InlineData("PUT")]
        [InlineData("DELETE")]
        public async Task SetOrRemoveItemPhoto_WhenSignedOut_Answers401(string method)
        {
            Guid itemId = await CreateItemAsync();

            using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), PhotoPath(itemId)) { Content = method == "PUT" ? PhotoForm(TestPhotos.Jpeg) : null };
            HttpResponseMessage response = await Client.SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("PUT")]
        [InlineData("DELETE")]
        public async Task SetOrRemoveItemPhoto_ForAnAccountWithoutTheWriteRole_Answers403(string method)
        {
            Guid itemId = await CreateItemAsync();
            await CreateAccountAsync("reader@example.com", Array.Empty<string>());
            AuthResponse reader = await SignInAsync("reader@example.com");

            HttpResponseMessage response = await SendPhotoAsync(new HttpMethod(method), itemId, reader.Token, method == "PUT" ? PhotoForm(TestPhotos.Jpeg) : null);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Theory]
        [InlineData("PUT")]
        [InlineData("DELETE")]
        public async Task SetOrRemoveItemPhoto_WhenItemDoesNotExist_Answers404(string method)
        {
            AuthResponse writer = await SignInAsWriterAsync();

            HttpResponseMessage response = await SendPhotoAsync(new HttpMethod(method), Guid.NewGuid(), writer.Token, method == "PUT" ? PhotoForm(TestPhotos.Jpeg) : null);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Empty(await StoredPhotoFilesAsync());
        }

        [Fact]
        public async Task SetItemPhoto_ForAWriteAccount_StoresItAndAnswersUrlsThatNeedNoToken()
        {
            Guid itemId = await CreateItemAsync();
            AuthResponse writer = await SignInAsWriterAsync();

            HttpResponseMessage response = await SendPhotoAsync(HttpMethod.Put, itemId, writer.Token, PhotoForm(TestPhotos.Jpeg));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Item item = (await response.Content.ReadFromJsonAsync<Item>())!;
            Assert.NotNull(item.Photo);
            Assert.Single(await StoredPhotoFilesAsync());
            // The shelf in memory makes no thumbnails, so the size is missing; but the URL passed its signature check without
            // a token, as the same URL with its signature changed does not.
            string tampered = item.Photo.ThumbnailUrl.Replace($"{ItemRoutes.PhotoSignatureQuery}=", $"{ItemRoutes.PhotoSignatureQuery}=x");
            Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync(item.Photo.ThumbnailUrl)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Client.GetAsync(tampered)).StatusCode);
        }

        [Fact]
        public async Task RemoveItemPhoto_ForAWriteAccount_AnswersTheItemWithoutItAndItsUrlsStopServingIt()
        {
            Guid itemId = await CreateItemAsync();
            AuthResponse writer = await SignInAsWriterAsync();
            Item withPhoto = (await (await SendPhotoAsync(HttpMethod.Put, itemId, writer.Token, PhotoForm(TestPhotos.Jpeg))).Content.ReadFromJsonAsync<Item>())!;

            HttpResponseMessage response = await SendPhotoAsync(HttpMethod.Delete, itemId, writer.Token, null);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Null((await response.Content.ReadFromJsonAsync<Item>())!.Photo);
            Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync(withPhoto.Photo!.PreviewUrl)).StatusCode);
        }

        [Fact]
        public async Task SetItemPhoto_WhenTheMultipartBodyIsCutOff_Answers400()
        {
            Guid itemId = await CreateItemAsync();
            AuthResponse writer = await SignInAsWriterAsync();
            ByteArrayContent cutOff = new ByteArrayContent(Encoding.ASCII.GetBytes("--photo\r\nContent-Disposition: form-data; name=\"photo\"; filename=\"drill.jpg\"\r\n\r\njpeg bytes, cut off"));
            cutOff.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=photo");

            HttpResponseMessage response = await SendPhotoAsync(HttpMethod.Put, itemId, writer.Token, cutOff);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        private static string PhotoPath(Guid itemId)
        {
            return $"/api/Item/{itemId}/photo";
        }

        private static MultipartFormDataContent PhotoForm(byte[] photo)
        {
            MultipartFormDataContent form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(photo), "photo", "drill.jpg");
            return form;
        }

        private async Task<HttpResponseMessage> SendPhotoAsync(HttpMethod method, Guid itemId, string token, HttpContent? content)
        {
            using (HttpRequestMessage request = new HttpRequestMessage(method, PhotoPath(itemId)) { Content = content })
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                return await Client.SendAsync(request);
            }
        }

        private async Task<AuthResponse> SignInAsWriterAsync()
        {
            await CreateAccountAsync("writer@example.com", new[] { UserRole.Write });
            return await SignInAsync("writer@example.com");
        }

        private async Task<IReadOnlyList<StoredPhotoFile>> StoredPhotoFilesAsync()
        {
            using (IServiceScope scope = App.Services.CreateScope())
            {
                return await scope.ServiceProvider.GetRequiredService<IItemPhotoStore>().ListAsync(CancellationToken.None);
            }
        }

        private async Task<Guid> CreateItemAsync()
        {
            // An account of its own adds the item, so a test's other accounts are its own to make.
            User adder = await CreateAccountAsync($"adder-{Guid.NewGuid():N}@example.com", new[] { UserRole.Write });

            using (IServiceScope scope = App.Services.CreateScope())
            {
                string locationId = $"photos-{Guid.NewGuid():N}";
                await scope.ServiceProvider.GetRequiredService<ILocationService>().CreateLocationAsync(locationId, "Photo shelf");
                Item item = await scope.ServiceProvider.GetRequiredService<IItemService>().CreateItemAsync("Drill", locationId, adder.Id);
                return item.Id;
            }
        }
    }
}
