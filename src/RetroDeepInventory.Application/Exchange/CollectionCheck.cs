using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange;

internal static class CollectionCheck
{
    /// <summary>Applique aux données reçues les règles de la saisie.</summary>
    public static void Verify(IReadOnlyList<HardwareItem> items)
    {
        foreach (var item in items)
        {
            var problems = HardwareValidator.Validate(HardwareMapper.ToDraft(item));
            var isConsistent = problems.Count == 0
                && Enum.IsDefined(item.Model!.Kind)
                && Enum.IsDefined(item.Working)
                && item.Model.NormalizedKey == HardwareModel.KeyOf(item.Model.Manufacturer, item.Model.Name)
                && item.Attachments.TrueForAll(file => Enum.IsDefined(file.Kind) && AttachmentRules.IsStoredName(file.StoredName));
            if (!isConsistent)
            {
                throw new ImportRejectedException(ImportProblem.UnsafeContent, string.Join(", ", problems));
            }
        }
    }
}
