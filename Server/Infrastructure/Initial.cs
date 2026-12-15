using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Mavio.Flow.Infrastructure;

[DbContext(typeof(ProductDb))]
[Migration("202612150001_Initial")]
public sealed class Initial : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE workspaces (
            "Id" uuid PRIMARY KEY,
            "ExpiresAt" timestamptz NOT NULL,
            "Version" bigint NOT NULL CONSTRAINT workspace_version_positive CHECK ("Version" >= 0),
            "Document" jsonb NOT NULL CHECK (jsonb_typeof("Document") = 'object')
        );
        CREATE INDEX "IX_workspaces_ExpiresAt" ON workspaces ("ExpiresAt");
        """);

    protected override void Down(MigrationBuilder migration) => migration.DropTable("workspaces");
}
