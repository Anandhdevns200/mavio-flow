-- Reference schema. The versioned EF migration is the deployment source of truth.
CREATE TABLE workspaces (
    "Id" uuid PRIMARY KEY,
    "ExpiresAt" timestamptz NOT NULL,
    "Version" bigint NOT NULL CHECK ("Version" >= 0),
    "Document" jsonb NOT NULL CHECK (jsonb_typeof("Document") = 'object')
);
CREATE INDEX "IX_workspaces_ExpiresAt" ON workspaces ("ExpiresAt");

CREATE TABLE staff (
    "Id" uuid PRIMARY KEY,
    "Email" varchar(254) NOT NULL UNIQUE,
    "PasswordHash" text NOT NULL,
    "Role" text NOT NULL CHECK ("Role" IN ('StaffAdmin', 'StaffAuditor')),
    "Enabled" boolean NOT NULL
);
