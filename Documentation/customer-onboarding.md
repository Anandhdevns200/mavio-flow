# Customer onboarding

Enable `Customer__Enabled=true` on a development or staging API connected to persistent PostgreSQL. Set `Customer__PublicOrigin` to the application's HTTPS origin. The API applies its migrations at startup. Customer onboarding is disabled by default on the public demo.

Set `Customer__Email__From` to a verified Resend sender and set `Customer__Email__ApiKey` through the hosting environment's secret settings. Customer mail uses the [Resend email API](https://resend.com/docs/api-reference/emails/send-email).

1. Open `/customer` and request a verification code. Use the code from your inbox to verify your email and set your password.
2. Sign in and create an organization. Your account becomes its owner.
3. Select the organization, enter the employee's email, and send the invitation.
4. The employee verifies and signs in with the invited address, then enters their emailed invitation code within 48 hours.
5. Use **Forgot password?** on the sign-in form to request a reset code. Set a new password with the emailed code. Password reset revokes existing customer sessions.

Verification and password reset codes expire after 30 minutes. Codes are stored as hashes and consumed atomically. Existing customer accounts from the previous foundation must verify their email and set a password before signing in. Their organization memberships are retained. Customer sessions do not grant demo or staff roles. Delivery failures can be retried by requesting a new code or sending another invitation.

## PostgreSQL integration test

Start the API against a disposable PostgreSQL 17 database with `ASPNETCORE_ENVIRONMENT=Development` and `Customer__Enabled=true`. Set `Customer__PublicOrigin` to the API's loopback origin and `Customer__Email__PickupDirectory` to an empty directory outside the web root. The local test transport writes synthetic email in that directory. Use separate directories for separate API instances.

Set `PRODUCT_TEST_URL` to the API base URL and `PRODUCT_TEST_MAIL_DIRECTORY` to the pickup directory, then run `node Tests/Integration/customers.mjs` from the product repository. GitHub Actions runs the test against a fresh PostgreSQL service.

Multifactor authentication and tenant-authorized access to product data are still pending.
