using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Patika.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrailTitleSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:postgis", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");

            // Arama anahtarı: aksansız ve küçük harf ("Muğla" → "mugla"). İndekste kullanılabilmesi için
            // IMMUTABLE olmalı; unaccent'in kendisi değil (sözlüğü değişebilir), bu yüzden sözlüğü sabitleyen
            // bir sarmalayıcı yazıyoruz: PostgreSQL belgelerinin önerdiği yöntem.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION public.patika_search_key(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT lower(public.unaccent('public.unaccent'::regdictionary, $1)) $$;
                """);

            // Trigram GIN indeksi: hem LIKE '%parça%' hem de "benzer kelime" (<%) aramalarını hızlandırır.
            migrationBuilder.Sql("""
                CREATE INDEX ix_trails_title_search ON trails
                USING gin (public.patika_search_key(title) gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_trails_title_search;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.patika_search_key(text);");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
        }
    }
}
