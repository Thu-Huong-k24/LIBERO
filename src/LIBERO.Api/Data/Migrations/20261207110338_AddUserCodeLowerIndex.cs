using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LIBERO.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserCodeLowerIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Index biểu thức nên không nằm trong model EF (snapshot không đổi). Phục vụ tra cứu độc giả theo mã
            // không phân biệt hoa/thường (GET /api/readers/{code}/eligibility) và chặn hai mã chỉ khác hoa/thường.
            migrationBuilder.Sql("CREATE UNIQUE INDEX IF NOT EXISTS uq_users_user_code_lower ON users (lower(user_code));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS uq_users_user_code_lower;");
        }
    }
}
