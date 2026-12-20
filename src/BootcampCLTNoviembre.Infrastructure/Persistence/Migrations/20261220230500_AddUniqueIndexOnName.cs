using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BootcampCLTNoviembre.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueIndexOnName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Respaldo a nivel de base de datos para la regla "no puede haber dos productos
            // con el mismo nombre (sin distinguir mayusculas/minusculas)". Replica exactamente
            // database/01_create_tables.sql. EF Fluent API no soporta indices por expresion,
            // por eso se define con SQL crudo en la migracion.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_products_name_lower ON public.products (lower(name));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS public.ux_products_name_lower;");
        }
    }
}
