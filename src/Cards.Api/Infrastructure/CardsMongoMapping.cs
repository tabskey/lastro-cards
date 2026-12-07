using Cards.Api.Domain;

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;

namespace Cards.Api.Infrastructure;

public static class CardsMongoMapping
{
    private static readonly Lock Gate = new();
    private static bool _registered;

    public static void Register()
    {
        lock (Gate)
        {
            if (_registered)
                return;

            BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
            BsonSerializer.TryRegisterSerializer(new DecimalSerializer(BsonType.Decimal128));

            BsonClassMap.RegisterClassMap<Card>(cm =>
            {
                cm.MapConstructor(
                    typeof(Card).GetConstructor([typeof(string), typeof(string), typeof(string), typeof(decimal), typeof(CardStatus)])!,
                    nameof(Card.Last4), nameof(Card.HolderName), nameof(Card.Expiry), nameof(Card.Limit), nameof(Card.Status));
                cm.MapMember(c => c.Last4).SetElementName("last4");
                cm.MapMember(c => c.HolderName).SetElementName("holderName");
                cm.MapMember(c => c.Expiry).SetElementName("expiry");
                cm.MapMember(c => c.Limit).SetElementName("limit");
                cm.MapMember(c => c.Status).SetElementName("status").SetSerializer(new EnumSerializer<CardStatus>(BsonType.String));
            });

            BsonClassMap.RegisterClassMap<CustomerCards>(cm =>
            {
                cm.MapConstructor(
                    typeof(CustomerCards).GetConstructor(
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                        [typeof(Guid), typeof(Guid), typeof(int), typeof(decimal), typeof(IReadOnlyList<Card>)])!,
                    nameof(CustomerCards.CustomerId), nameof(CustomerCards.ProposalId), nameof(CustomerCards.MaxCards),
                    nameof(CustomerCards.LimitPerCard), nameof(CustomerCards.Cards));
                cm.MapIdMember(c => c.CustomerId);
                cm.MapMember(c => c.ProposalId).SetElementName("proposalId");
                cm.MapMember(c => c.MaxCards).SetElementName("maxCards");
                cm.MapMember(c => c.LimitPerCard).SetElementName("limitPerCard");
                cm.MapMember(c => c.Cards).SetElementName("cards");
            });

            _registered = true;
        }
    }
}
