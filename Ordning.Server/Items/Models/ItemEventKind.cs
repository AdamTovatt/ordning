using System.Text.Json.Serialization;

namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// What happened to an item, as its history records it, named as <see cref="ItemEventKindNames"/> says.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ItemEventKind>))]
    public enum ItemEventKind
    {
        /// <summary>The item was added to Ordning, in a location: always its first event.</summary>
        [JsonStringEnumMemberName(ItemEventKindNames.Added)]
        Added,

        /// <summary>The item was taken out of its usual location, with or without a note.</summary>
        [JsonStringEnumMemberName(ItemEventKindNames.TakenOut)]
        TakenOut,

        /// <summary>A new note was given while the item was out, replacing the current one.</summary>
        [JsonStringEnumMemberName(ItemEventKindNames.Note)]
        Note,

        /// <summary>The item was put back in its usual location.</summary>
        [JsonStringEnumMemberName(ItemEventKindNames.PutBack)]
        PutBack,

        /// <summary>The item was moved to another location, which became its usual one.</summary>
        [JsonStringEnumMemberName(ItemEventKindNames.Moved)]
        Moved,
    }
}
