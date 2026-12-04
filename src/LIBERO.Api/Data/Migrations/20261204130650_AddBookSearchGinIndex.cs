using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LIBERO.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookSearchGinIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_books_search_text_gin ON books USING gin (search_text gin_trgm_ops);");

            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_normalize_search_text(input_text text)
                RETURNS text
                LANGUAGE sql
                STABLE
                AS $$
                    SELECT trim(regexp_replace(
                        lower(translate(unaccent(coalesce(input_text, '')), 'đĐ', 'dd')),
                        '\s+', ' ', 'g'
                    ));
                $$;

                CREATE OR REPLACE FUNCTION fn_build_book_search_text(
                    p_book_id bigint,
                    p_title text,
                    p_isbn text,
                    p_call_number text
                )
                RETURNS varchar(1000)
                LANGUAGE sql
                STABLE
                AS $$
                    SELECT left(trim(regexp_replace(concat_ws(' ',
                        fn_normalize_search_text(p_title),
                        (
                            SELECT string_agg(fn_normalize_search_text(a.author_name), ' ' ORDER BY ba.author_order, a.author_id)
                            FROM book_authors ba
                            JOIN authors a ON a.author_id = ba.author_id
                            WHERE ba.book_id = p_book_id
                        ),
                        fn_normalize_search_text(p_isbn),
                        lower(regexp_replace(coalesce(p_isbn, ''), '[-\s]+', '', 'g')),
                        fn_normalize_search_text(p_call_number)
                    ), '\s+', ' ', 'g')), 1000)::varchar(1000);
                $$;

                CREATE OR REPLACE FUNCTION fn_trg_books_search_text()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    NEW.search_text := fn_build_book_search_text(NEW.book_id, NEW.title, NEW.isbn, NEW.call_number);
                    RETURN NEW;
                END;
                $$;

                CREATE OR REPLACE TRIGGER trg_books_refresh_search_text
                    BEFORE INSERT OR UPDATE OF title, isbn, call_number ON books
                    FOR EACH ROW EXECUTE FUNCTION fn_trg_books_search_text();

                CREATE OR REPLACE FUNCTION fn_trg_book_authors_search_text()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' AND OLD.book_id IS DISTINCT FROM NEW.book_id THEN
                        UPDATE books
                        SET search_text = fn_build_book_search_text(book_id, title, isbn, call_number)
                        WHERE book_id = OLD.book_id;
                    END IF;

                    UPDATE books
                    SET search_text = fn_build_book_search_text(book_id, title, isbn, call_number)
                    WHERE book_id = COALESCE(NEW.book_id, OLD.book_id);

                    RETURN NULL;
                END;
                $$;

                CREATE OR REPLACE TRIGGER trg_book_authors_refresh_search_text
                    AFTER INSERT OR UPDATE OR DELETE ON book_authors
                    FOR EACH ROW EXECUTE FUNCTION fn_trg_book_authors_search_text();

                CREATE OR REPLACE FUNCTION fn_trg_authors_search_text()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    IF OLD.author_name IS DISTINCT FROM NEW.author_name THEN
                        UPDATE books b
                        SET search_text = fn_build_book_search_text(b.book_id, b.title, b.isbn, b.call_number)
                        FROM book_authors ba
                        WHERE ba.book_id = b.book_id AND ba.author_id = NEW.author_id;
                    END IF;

                    RETURN NULL;
                END;
                $$;

                CREATE OR REPLACE TRIGGER trg_authors_refresh_search_text
                    AFTER UPDATE OF author_name ON authors
                    FOR EACH ROW EXECUTE FUNCTION fn_trg_authors_search_text();
                """);

            // Backfill toàn bộ sách đã có sẵn trước khi migration chạy.
            migrationBuilder.Sql(
                """
                UPDATE books
                SET search_text = fn_build_book_search_text(book_id, title, isbn, call_number);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_authors_refresh_search_text ON authors;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_trg_authors_search_text();");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_book_authors_refresh_search_text ON book_authors;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_trg_book_authors_search_text();");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_books_refresh_search_text ON books;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_trg_books_search_text();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_build_book_search_text(bigint, text, text, text);");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_normalize_search_text(text);");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_books_search_text_gin;");
            migrationBuilder.Sql("DROP EXTENSION IF EXISTS unaccent;");
            migrationBuilder.Sql("DROP EXTENSION IF EXISTS pg_trgm;");
        }
    }
}
