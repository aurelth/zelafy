using System.Reflection;
using Zelafy.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

internal static class Architecture
{
    // Todo assembly novo da solução entra aqui: as regras passam a valer para ele sem mudar os testes.
    public static readonly Assembly[] Assemblies =
    [
        typeof(Result).Assembly,
        typeof(Program).Assembly,
        typeof(PersistenceServiceCollectionExtensions).Assembly,
    ];
}
