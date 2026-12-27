using System.Globalization;
using System.Net;
using System.Text.Json;
using Zelafy.SharedKernel.PostalCodes;

namespace Zelafy.PostalCodes;

/// <summary>Um serviço público de CEP: o endereço da consulta e como ler o que ele responde.</summary>
internal abstract class PostalCodeSource
{
    // Nenhum nome de rua, bairro ou cidade chega perto disto: um texto maior não é um endereço.
    private const int MaximumTextLength = 120;

    /// <summary>O nome do serviço, para o log.</summary>
    public abstract string Name { get; }

    public abstract Uri AddressOf(string postalCode);

    /// <summary>
    /// O que a resposta diz: o endereço, <see cref="PostalCodeLookup.NotFound"/> se o serviço garante que o CEP não
    /// existe, ou <see cref="PostalCodeLookup.Unavailable"/> se não dá para saber por ele.
    /// </summary>
    public abstract PostalCodeLookup Read(string postalCode, HttpStatusCode status, JsonElement? body);

    protected static PostalCodeLookup Address(string postalCode, string? street, string? neighborhood, string? city, string? state, string? ibgeCode = null)
        => city is null || state is not { Length: 2 }
            ? PostalCodeLookup.Unavailable
            : PostalCodeLookup.Found(new PostalCodeAddress(
                postalCode,
                street,
                neighborhood,
                city,
                state.ToUpperInvariant(),
                int.TryParse(ibgeCode, NumberStyles.None, CultureInfo.InvariantCulture, out var code) ? code : null));

    /// <summary>O texto do campo, aparado; nulo se ele falta, está vazio ou não é um texto de tamanho razoável.</summary>
    protected static string? Text(JsonElement body, string field)
        => body.ValueKind == JsonValueKind.Object
           && body.TryGetProperty(field, out var value)
           && value.ValueKind == JsonValueKind.String
           && value.GetString()!.Trim() is { Length: > 0 and <= MaximumTextLength } text
           && !text.Any(char.IsControl)
            ? text
            : null;
}

/// <summary>
/// A BrasilAPI, consultada primeiro: ela própria pergunta a vários serviços. Não diz o código do IBGE, e o 404 dela não
/// garante que o CEP não existe (é também o que responde quando os serviços dela falham): nesse caso, quem decide é o
/// seguinte.
/// </summary>
internal sealed class BrasilApiSource : PostalCodeSource
{
    public override string Name => "BrasilAPI";

    public override Uri AddressOf(string postalCode) => new($"https://brasilapi.com.br/api/cep/v1/{postalCode}");

    public override PostalCodeLookup Read(string postalCode, HttpStatusCode status, JsonElement? body)
        => status == HttpStatusCode.OK && body is { } json
            ? Address(postalCode, Text(json, "street"), Text(json, "neighborhood"), Text(json, "city"), Text(json, "state"))
            : PostalCodeLookup.Unavailable;
}

/// <summary>O ViaCEP, a reserva. Um CEP que não existe vem com 200 e <c>"erro"</c> (já foi texto e já foi booleano).</summary>
internal sealed class ViaCepSource : PostalCodeSource
{
    public override string Name => "ViaCEP";

    public override Uri AddressOf(string postalCode) => new($"https://viacep.com.br/ws/{postalCode}/json/");

    public override PostalCodeLookup Read(string postalCode, HttpStatusCode status, JsonElement? body)
    {
        if (status != HttpStatusCode.OK || body is not { ValueKind: JsonValueKind.Object } json)
        {
            return PostalCodeLookup.Unavailable;
        }

        var missing = json.TryGetProperty("erro", out var error)
            && (error.ValueKind == JsonValueKind.True || (error.ValueKind == JsonValueKind.String && error.GetString() == "true"));

        return missing
            ? PostalCodeLookup.NotFound
            : Address(postalCode, Text(json, "logradouro"), Text(json, "bairro"), Text(json, "localidade"), Text(json, "uf"), Text(json, "ibge"));
    }
}
