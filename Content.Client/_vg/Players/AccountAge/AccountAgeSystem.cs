using Content.Shared._vg.Players.AccountAge;

namespace Content.Client._vg.Players.AccountAge;

/// <summary>
/// _vg: client half of the account-age gate. Receives <see cref="AccountAgeMessage"/>
/// from the server and caches the local player's account age so the shared
/// <see cref="Content.Shared._vg.Roles.AccountAgeRequirement"/> can gate the lobby UI.
/// </summary>
public sealed class AccountAgeSystem : SharedAccountAgeSystem
{
    private TimeSpan _accountAge;

    public override TimeSpan LocalAccountAge => _accountAge;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<AccountAgeMessage>(OnAccountAge);
    }

    private void OnAccountAge(AccountAgeMessage message)
    {
        _accountAge = message.AccountAge;
    }
}
