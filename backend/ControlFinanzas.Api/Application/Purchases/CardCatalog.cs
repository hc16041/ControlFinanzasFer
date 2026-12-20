using ControlFinanzas.Api.Application.Common;

namespace ControlFinanzas.Api.Application.Purchases;

public sealed record CardDefinition(string Id, string Name, decimal? CashbackLimit);

public static class CardCatalog
{
    public static readonly IReadOnlyList<CardDefinition> Cards =
    [
        new("niu", "Niu de crédito", 35m),
        new("emma", "Emma Credicomer", 20m),
        new("bac", "BAC Economía Gold", 35m),
        new("uno", "UNO Cuscatlán", null),
        new("one", "One Atlántida", null),
        new("agricola_platinum", "Banco Agrícola Platinum (Visa)", null),
        new("agricola_gold", "Banco Agrícola Gold", null)
    ];

    public static readonly IReadOnlyList<string> CapCardIds = ["niu", "bac", "emma"];

    public static readonly IReadOnlyList<string> Categories =
    [
        "online",
        "gasolina_uno",
        "gasolina_otras",
        "supermercado",
        "restaurantes",
        "servicios",
        "electronica",
        "otros"
    ];

    private static readonly IReadOnlyDictionary<string, CardDefinition> CardsById =
        Cards.ToDictionary(card => card.Id, StringComparer.OrdinalIgnoreCase);

    public static CardDefinition RequireCard(string? cardId)
    {
        var normalized = cardId?.Trim();
        if (string.IsNullOrEmpty(normalized) || !CardsById.TryGetValue(normalized, out var card))
        {
            throw AppException.BadRequest("INVALID_CARD", "La tarjeta indicada no es válida.");
        }

        return card;
    }

    public static string CardName(string cardId) =>
        CardsById.TryGetValue(cardId, out var card) ? card.Name : cardId;

    public static string RequireCategory(string? category)
    {
        var normalized = category?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || !Categories.Contains(normalized))
        {
            throw AppException.BadRequest("INVALID_CATEGORY", "La categoría de compra no es válida.");
        }

        return normalized;
    }
}
