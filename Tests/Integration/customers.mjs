import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const base = process.env.PRODUCT_TEST_URL ?? 'http://127.0.0.1:5091';
const run = randomUUID();
const password = 'phase-one-test-password';

function client() {
  let cookie = '';
  return async (path, status, data) => {
    const response = await fetch(base + '/api/customer' + path, {
      method: data === undefined ? 'GET' : 'POST',
      headers: {
        'Content-Type': 'application/json',
        'X-Product-Request': '1',
        ...(cookie ? { Cookie: cookie } : {}),
      },
      body: data === undefined ? undefined : JSON.stringify(data),
    });
    const body = await response.text();
    assert.equal(response.status, status, path + ' ' + body);
    const session = response.headers.get('set-cookie');
    if (session) cookie = session.split(';')[0];
    return body && JSON.parse(body);
  };
}

assert.equal((await fetch(base + '/health/ready')).status, 200);
const owner = client();
const outsider = client();
const employee = client();
const employeeEmail = run + '+employee@example.test';
const ownerEmail = run + '+owner@example.test';
await owner('/organizations', 401);
await owner('/signup', 200, { email: ownerEmail, password });
await outsider('/signup', 409, { email: ownerEmail.toUpperCase(), password });
await outsider('/signup', 200, { email: run + '+outsider@example.test', password });
await employee('/signup', 200, { email: employeeEmail, password });

const organization = await owner('/organizations', 200, { name: 'Test organization' });
const otherOrganization = await outsider('/organizations', 200, { name: 'Other organization' });
assert.equal(organization.role, 'Owner');
assert.deepEqual(await owner('/organizations', 200), [organization]);
assert.deepEqual(await outsider('/organizations', 200), [otherOrganization]);
assert.deepEqual(await employee('/organizations', 200), []);
const invitePath = '/organizations/' + organization.id + '/invitations';
await outsider(invitePath, 404, { email: employeeEmail });

const { code } = await owner(invitePath, 200, { email: employeeEmail });
await outsider('/invitations/accept', 404, { code });
const attempts = await Promise.allSettled([
  employee('/invitations/accept', 200, { code }),
  employee('/invitations/accept', 200, { code }),
]);
assert.equal(attempts.filter(result => result.status === 'fulfilled').length, 1);
const rejection = attempts.find(result => result.status === 'rejected');
assert.equal(rejection.reason.actual, 404);
assert.deepEqual(await employee('/organizations', 200), [{ ...organization, role: 'Employee' }]);
await employee(invitePath, 404, { email: ownerEmail });
await employee('/invitations/accept', 404, { code });
await owner('/logout', 204, {});
await owner('/organizations', 401);
await owner('/login', 200, { email: ownerEmail, password });
assert.deepEqual(await owner('/organizations', 200), [organization]);
console.log('PostgreSQL customer onboarding and tenant isolation passed.');
