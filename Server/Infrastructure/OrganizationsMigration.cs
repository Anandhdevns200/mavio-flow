using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Mavio.Flow.Infrastructure;

[DbContext(typeof(ProductDb))]
[Migration("202612160001_Organizations")]
public sealed class OrganizationsMigration : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE organizations (
            "Id" uuid PRIMARY KEY,
            "Name" varchar(120) NOT NULL CHECK (length(btrim("Name")) > 0),
            "WorkspaceDocument" jsonb NOT NULL CHECK (jsonb_typeof("WorkspaceDocument") = 'object'),
            "WorkspaceVersion" bigint NOT NULL CHECK ("WorkspaceVersion" >= 0)
        );
        CREATE TABLE organization_memberships (
            "OrganizationId" uuid NOT NULL REFERENCES organizations ("Id") ON DELETE CASCADE,
            "MemberId" uuid NOT NULL,
            "Role" varchar(32) NOT NULL,
            PRIMARY KEY ("OrganizationId", "MemberId")
        );
        CREATE INDEX "IX_organization_memberships_MemberId" ON organization_memberships ("MemberId");
        """);

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("organization_memberships");
        migration.DropTable("organizations");
    }
}
