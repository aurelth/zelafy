namespace Zelafy.Api.Endpoints;

/// <summary>
/// Um grupo de endpoints. Cada funcionalidade tem o seu e o <c>Program</c> não sabe quais existem:
/// o host mapeia todos os módulos registrados.
/// </summary>
internal interface IEndpointModule
{
    void Map(IEndpointRouteBuilder endpoints);
}
