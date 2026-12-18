namespace Ordning.Server.Users.Commands
{
    /// <summary>
    /// What one run of a user command was asked to do, parsed from the process's arguments
    /// (<see cref="UserCommand.Parse"/>): <see cref="CreateUserArguments"/>, <see cref="ResetPasswordArguments"/>
    /// or <see cref="SetRolesArguments"/>.
    /// </summary>
    public abstract record UserCommandArguments;
}
