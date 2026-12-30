using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange;

internal static class CollectionCheck
{
    /// <summary>Applique aux données reçues les règles de la saisie.</summary>
    public static void Verify(IReadOnlyList<HardwareItem> items)
    {
        foreach (var item in items)
        {
            // Renommer la plate-forme MSX ne rend pas dangereuses les fiches de ses cartouches.
            var draft = HardwareMapper.ToDraft(item) with { HasSccChip = false, IsMegaRom = false };
            var problems = HardwareValidator.Validate(draft);
            var isConsistent = problems.Count == 0
                && Enum.IsDefined(item.Model!.Kind)
                && Enum.IsDefined(item.Working)
                && Enum.IsDefined(item.Rarity)
                && item.Model.NormalizedKey == HardwareModel.KeyOf(item.Model.Kind, item.Model.Name, item.Model.Edition)
                && (item.WorkFormat is not { } format || Enum.IsDefined(format))
                && item.Attachments.TrueForAll(file => Enum.IsDefined(file.Kind) && AttachmentRules.IsStoredName(file.StoredName));
            if (!isConsistent)
            {
                throw new ImportRejectedException(ImportProblem.UnsafeContent, string.Join(", ", problems));
            }
        }
    }
}
