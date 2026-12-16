using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Mavio.Flow.Infrastructure;

[DbContext(typeof(ProductDb))]
[Migration("202612160003_CustomerEmail")]
public sealed class CustomerEmailMigration : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE customers
            ADD COLUMN "EmailVerified" boolean NOT NULL DEFAULT false,
            ADD COLUMN "SessionVersion" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
            ADD COLUMN "ActionHash" varchar(64),
            ADD COLUMN "ActionExpiresAt" timestamptz;
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE customers DROP COLUMN "EmailVerified", DROP COLUMN "SessionVersion",
            DROP COLUMN "ActionHash", DROP COLUMN "ActionExpiresAt";
        """);
}
