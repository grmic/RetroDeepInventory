using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.UI.Tests;

internal sealed class FakeStorage(Exception? failure = null) : IStorageInitializer
{
    public Task InitializeAsync(CancellationToken cancellationToken) =>
        failure is null ? Task.CompletedTask : Task.FromException(failure);
}

internal sealed class FakeList<T>(params string[] names) : IReferenceListService<T>
    where T : ReferenceEntry
{
    private readonly List<ReferenceItem> _items = [.. names.Select(name => new ReferenceItem(Guid.NewGuid(), name))];

    public Exception? Failure { get; set; }

    public Task<IReadOnlyList<ReferenceItem>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReferenceItem>>([.. _items]);

    public Task<ReferenceListOutcome> AddAsync(string name, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            return Task.FromException<ReferenceListOutcome>(Failure);
        }

        if (_items.Any(item => item.Name == name))
        {
            return Task.FromResult(ReferenceListOutcome.DuplicateName);
        }

        _items.Add(new ReferenceItem(Guid.NewGuid(), name));
        return Task.FromResult(ReferenceListOutcome.Success);
    }

    public Task<ReferenceListOutcome> RenameAsync(Guid id, string name, CancellationToken cancellationToken)
    {
        var index = _items.FindIndex(item => item.Id == id);
        _items[index] = new ReferenceItem(id, name);
        return Task.FromResult(ReferenceListOutcome.Success);
    }

    public Task<ReferenceListOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_items.RemoveAll(item => item.Id == id) == 1
            ? ReferenceListOutcome.Success
            : ReferenceListOutcome.NotFound);
}
