using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProyectoRecetas.Models; // Para que reconozca tus modelos Receta, etc.

namespace ProyectoRecetas.Data
{
    // IMPORTANTE: Heredar de IdentityDbContext, no de DbContext a secas
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Aquí "registras" tus tablas para que la BD las cree
        public DbSet<Receta> Recetas { get; set; }
        public DbSet<Ingrediente> Ingredientes { get; set; }
        public DbSet<AgendaReceta> AgendaRecetas { get; set; }

    }
}