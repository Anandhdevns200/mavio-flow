# Customer onboarding

Enable `Customer__Enabled=true` in a development or staging API connected to a persistent PostgreSQL database. Open `/customer` to create a customer account, create an organization, or join an organization as an employee. The API applies its migrations at startup. Keep customer onboarding disabled on the public demo.

1. Sign up with an email address and a password of at least 12 characters.
2. Create an organization. Your account becomes its owner.
3. Select the organization and enter the employee's email address to generate a one-time code. Share the code privately with the employee within 48 hours.
4. The employee signs up or signs in using the invited email address and enters the code on the customer page.

Codes are stored as hashes and consumed atomically when the membership is created. Customer sessions use a dedicated cookie and do not grant demo or staff roles. This iteration uses manual invitation delivery. Email verification for general sign-up, password recovery, MFA, and customer access to product data are still pending.

## PostgreSQL integration test

Start the API against a disposable PostgreSQL 17 database with `ASPNETCORE_ENVIRONMENT=Development` and `Customer__Enabled=true`. Set `PRODUCT_TEST_URL` to the API base URL and run `node Tests/Integration/customers.mjs` from the product repository. The test creates synthetic accounts and organizations. GitHub Actions runs this test against a fresh PostgreSQL service.
