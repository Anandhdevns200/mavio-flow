using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Mavio.Flow.Infrastructure;

[DbContext(typeof(ProductDb))]
[Migration("202612150002_Staff")]
public sealed class StaffMigration : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE staff (
            "Id" uuid PRIMARY KEY,
            "Email" varchar(254) NOT NULL UNIQUE,
            "PasswordHash" text NOT NULL,
            "Role" text NOT NULL CHECK ("Role" IN ('StaffAdmin', 'StaffAuditor')),
            "Enabled" boolean NOT NULL
        );
        """);

    protected override void Down(MigrationBuilder migration) => migration.DropTable("staff");
}
