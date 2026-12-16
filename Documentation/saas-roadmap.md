# SaaS implementation checklist

The existing demo uses a signed cookie and an expiring, seeded PostgreSQL workspace.
Staff credentials are configured separately and staff access is disabled on the
public demo. Render currently runs container-local PostgreSQL for the demo.
Customer environments require persistent PostgreSQL with verified backups.

- [x] Define separate organizations and memberships and add an additive migration.
- [x] Create organizations and owner memberships in a single database transaction.
- [x] List organizations through the requesting member's membership.
- [ ] Add customer Identity accounts, email verification, password recovery, MFA,
  JWT and rotated refresh tokens. Integrate member IDs with Identity.
- [ ] Implement onboarding, invitation redemption, organization switching and
  permission checks. Verify tenant isolation against PostgreSQL before allowing
  customer workspace operations.
- [ ] Move business operations behind tenant authorization. Review each workflow
  for actor identity, permissions, audit history, concurrency and reporting.
- [ ] Implement subscription lifecycle and Razorpay test-mode checkout, including
  webhook verification and replay handling. Obtain approval for live payments.
- [ ] Build a separately authorized super-admin portal for customers and billing.
- [ ] Connect the corporate site to verified trial and sign-in URLs.
- [ ] Validate complete customer journeys, backup restoration, rollback,
  monitoring, responsive layouts and deployment in staging.
- [ ] Publish customer onboarding and administrator guides. Obtain approval
  before paid provisioning or breaking database changes.
