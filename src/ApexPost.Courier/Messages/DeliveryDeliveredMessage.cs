using ApexPost.Courier.Models;
using CommunityToolkit.Mvvm.Messaging.Messages;

namespace ApexPost.Courier.Messages;

/// <summary>Sent when a delivery is marked as delivered; the list refreshes its summary. Replaces the MessagingCenter message.</summary>
public sealed class DeliveryDeliveredMessage(Delivery delivery) : ValueChangedMessage<Delivery>(delivery);
