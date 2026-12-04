using DocChat.Core.Documentos;
using DocChat.Core.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace DocChat.Infra.Dados;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentPage> DocumentPages => Set<DocumentPage>();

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

        modelBuilder.Entity<Document>(documento =>
        {
            documento.Property(d => d.NomeArquivo).HasMaxLength(RegrasDeDocumento.TamanhoMaximoNomeArquivo);
            documento.Property(d => d.Erro).HasMaxLength(500);

            // Texto ("Pronto") em vez de número: o banco fica legível e a ordem do enum pode mudar.
            documento.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);

            // Os documentos são sempre lidos por usuário, do mais recente para o mais antigo.
            documento.HasIndex(d => new { d.UserId, d.CriadoEm });

            // Apagar uma conta apaga os documentos dela.
            documento.HasOne<User>()
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DocumentPage>(pagina =>
        {
            pagina.HasKey(p => new { p.DocumentId, p.Numero });

            // Apagar um documento apaga as páginas dele.
            pagina.HasOne<Document>()
                .WithMany(d => d.Paginas)
                .HasForeignKey(p => p.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
