using System.Collections;
using System.Reflection;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Web;

/// <summary>
/// Efface d'une fiche lue tout ce que porte <see cref="PersonalDataAttribute"/>, avec les mêmes règles que l'export :
/// une nouvelle donnée personnelle est donc cachée dès sa création. Seules les photos restent, sans nom ni légende.
/// </summary>
internal static class PersonalDataEraser
{
    private static readonly NullabilityInfoContext Nullability = new();
    private static readonly Lock NullabilityLock = new();

    public static IEnumerable<HardwareItem> Erase(IEnumerable<HardwareItem> items) => items.Select(Erase).OfType<HardwareItem>();

    /// <returns><see langword="null"/> si toute la fiche est personnelle.</returns>
    public static HardwareItem? Erase(HardwareItem item)
    {
        if (item.IsPersonal)
        {
            return null;
        }

        var photos = item.Attachments.Where(file => file.Kind == AttachmentKind.Photo).Select(file => new Attachment
        {
            Id = file.Id,
            ItemId = file.ItemId,
            Order = file.Order,
            Kind = file.Kind,
            FileName = string.Empty,
            StoredName = file.StoredName,
            Size = file.Size,
            IsMain = file.IsMain,
        }).ToList();
        Clean(item);
        item.Attachments.AddRange(photos);
        return item;
    }

    /// <returns><see langword="false"/> si l'objet entier doit disparaître.</returns>
    private static bool Clean(object value)
    {
        var type = value.GetType();
        if (type.GetCustomAttribute<PersonalDataAttribute>() is not null)
        {
            return false;
        }

        if (value is ReferenceEntry)
        {
            return true;
        }

        foreach (var property in type.GetProperties().Where(property => property.CanWrite))
        {
            if (property.GetCustomAttribute<PersonalDataAttribute>() is not null)
            {
                if (!CanBeEmpty(property))
                {
                    return false;
                }

                property.SetValue(value, null);
            }
            else if (property.GetValue(value) is IList list)
            {
                foreach (var row in list.Cast<object>().Where(row => !Clean(row)).ToList())
                {
                    list.Remove(row);
                }
            }
            else if (property.PropertyType.Assembly == typeof(HardwareItem).Assembly && property.PropertyType.IsClass
                && property.GetValue(value) is { } child && !Clean(child))
            {
                property.SetValue(value, null);
            }
        }

        return true;
    }

    private static bool CanBeEmpty(PropertyInfo property)
    {
        if (property.PropertyType.IsValueType)
        {
            return Nullable.GetUnderlyingType(property.PropertyType) is not null;
        }

        lock (NullabilityLock)
        {
            return Nullability.Create(property).WriteState == NullabilityState.Nullable;
        }
    }
}
