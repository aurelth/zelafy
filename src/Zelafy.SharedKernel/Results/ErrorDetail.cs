namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Um problema em um campo, dentro de um erro de validação. Nunca carrega o valor informado
/// pelo usuário: ele pode ser um dado pessoal.
/// </summary>
/// <param name="Field">Nome do campo (vazio quando a regra vale para o pedido inteiro).</param>
/// <param name="Code">Código estável do problema, por exemplo "name.required".</param>
/// <param name="Message">Mensagem para o usuário.</param>
public sealed record ErrorDetail(string Field, string Code, string Message);
