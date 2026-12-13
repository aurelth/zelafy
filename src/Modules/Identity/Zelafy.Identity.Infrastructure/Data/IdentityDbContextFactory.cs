using Microsoft.EntityFrameworkCore.Design;

namespace Zelafy.Identity.Infrastructure.Data;

/// <summary>Só o <c>dotnet ef migrations add</c> usa: dá a ele o contexto sem precisar subir a API nem o banco.</summary>
internal sealed class IdentityDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args) => new(IdentityDbOptions.ForDesignTime());
}
