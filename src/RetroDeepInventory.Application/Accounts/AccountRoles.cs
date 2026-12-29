using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Accounts;

internal sealed partial class AccountService
{
    public async Task<IReadOnlyList<AccountRole>> ListRolesAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListRolesAsync(cancellationToken))
            .OrderBy(RankOf).ThenBy(role => role.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(role => role.Id)];

    public Task<AccountProblem?> SaveRoleAsync(Guid? id, string? name, AccountRights rights, CancellationToken cancellationToken) => RunAsync(
        async _ =>
        {
            if (id == AccountRole.Administration.Id)
            {
                return AccountProblem.FixedRole;
            }

            var roles = await store.ListRolesAsync(cancellationToken);
            var known = roles.FirstOrDefault(role => role.Id == id);
            if (id is not null && known is null)
            {
                return AccountProblem.RoleNotFound;
            }

            if (!ReferenceEntry.IsValidName(name))
            {
                return AccountProblem.InvalidName;
            }

            var wanted = ReferenceEntry.Normalize(name);
            if (roles.Any(role => role.Id != id && NamesOf(role).Contains(wanted)))
            {
                return AccountProblem.DuplicateName;
            }

            await store.SaveRoleAsync(
                new AccountRole
                {
                    Id = known?.Id ?? Guid.CreateVersion7(),
                    Name = known is { Name: null } && NamesOf(known).Contains(wanted) ? null : name.Trim(),
                    Rights = AccountRole.Complete(rights & AccountRole.Administration.Rights),
                },
                cancellationToken);
            audit.Write(AuditAction.RoleSaved, name.Trim(), AccountRole.Complete(rights & AccountRole.Administration.Rights).ToString());
            return null;
        },
        cancellationToken);

    public Task<AccountProblem?> DeleteRoleAsync(Guid id, CancellationToken cancellationToken) => RunAsync(
        async accounts =>
        {
            if (id == AccountRole.Administration.Id)
            {
                return AccountProblem.FixedRole;
            }

            if (accounts.Any(account => account.Role.Id == id))
            {
                return AccountProblem.RoleInUse;
            }

            if ((await store.ListRolesAsync(cancellationToken)).FirstOrDefault(role => role.Id == id) is not { } removed)
            {
                return AccountProblem.RoleNotFound;
            }

            await store.DeleteRoleAsync(id, cancellationToken);
            audit.Write(AuditAction.RoleDeleted, removed.Label);
            return null;
        },
        cancellationToken);

    private static int RankOf(AccountRole role) =>
        role.IsAdministration ? 3 : role.Id == AccountRole.Consultation.Id ? 0 : role.Id == AccountRole.ConsultationIa.Id ? 1 : 2;

    /// <summary>Un rôle fourni a un nom dans chaque langue : les deux sont pris.</summary>
    private static IEnumerable<string> NamesOf(AccountRole role) =>
        AppLanguage.All.Select(language => ReferenceEntry.Normalize(AppLanguage.In(language, () => role.Label)));

    private async Task<AccountRole?> FindRoleAsync(AccountRole role, CancellationToken cancellationToken) =>
        (await store.ListRolesAsync(cancellationToken)).FirstOrDefault(known => known.Id == role.Id);
}
