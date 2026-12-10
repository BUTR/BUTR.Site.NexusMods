using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Repository;

using System;
using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Application.Dispatch;

internal static class AppEventUnitOfWriteExtensions
{
    private static readonly ConditionalWeakTable<IAppEvent, IUnitOfWrite> UnitsOfWrite = new();

    extension(IAppEvent domainEvent)
    {
        public IUnitOfWrite? UnitOfWrite
        {
            get => UnitsOfWrite.TryGetValue(domainEvent, out var unitOfWrite) ? unitOfWrite : null;
            set
            {
                if (value is null) UnitsOfWrite.Remove(domainEvent);
                else UnitsOfWrite.AddOrUpdate(domainEvent, value);
            }
        }

        public IUnitOfWrite GetUnitOfWrite() => UnitsOfWrite.TryGetValue(domainEvent, out var unitOfWrite)
            ? unitOfWrite
            : throw new InvalidOperationException($"No unit of work is attached to {domainEvent.GetType().Name} — it must be dispatched through the event publisher.");
    }
}