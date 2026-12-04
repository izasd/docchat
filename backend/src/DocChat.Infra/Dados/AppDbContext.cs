using DocChat.Core.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace DocChat.Infra.Dados;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Ativa a extensão pgvector (CREATE EXTENSION IF NOT EXISTS vector). Ela traz o tipo
        // vector(N), onde ficam os embeddings, e os operadores de distância da busca por similaridade.
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<User>(usuario =>
        {
            usuario.Property(u => u.Nome).HasMaxLength(RegrasDeConta.TamanhoMaximoNome);
            usuario.Property(u => u.Email).HasMaxLength(RegrasDeConta.TamanhoMaximoEmail);
            usuario.HasIndex(u => u.Email).IsUnique();
        });
    }
}
