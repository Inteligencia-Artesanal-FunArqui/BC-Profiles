using Cortex.Mediator.Notifications;
using OsitoPolar.Profiles.Service.Shared.Domain.Model.Events;

namespace OsitoPolar.Profiles.Service.Shared.Application.Internal.EventHandlers;

public interface IEventHandler<in TEvent> : INotificationHandler<TEvent> where TEvent : IEvent
{
    
}