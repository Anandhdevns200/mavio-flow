import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { readdir, readFile } from 'node:fs/promises';
import { join } from 'node:path';

const base = process.env.PRODUCT_TEST_URL ?? 'http://127.0.0.1:5091';
const mailDirectory = process.env.PRODUCT_TEST_MAIL_DIRECTORY;
assert.ok(mailDirectory, 'Set PRODUCT_TEST_MAIL_DIRECTORY to the development email pickup directory.');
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

async function messagesFor(address, subjectFragment) {
  const messages = await Promise.all((await readdir(mailDirectory)).filter(file => file.endsWith('.json'))
    .map(async file => JSON.parse(await readFile(join(mailDirectory, file), 'utf8'))));
  return messages.filter(email => email.to.toLowerCase() === address.toLowerCase() && email.subject.includes(subjectFragment));
}

async function emailCode(address, subjectFragment) {
  const messages = await messagesFor(address, subjectFragment);
  assert.equal(messages.length, 1);
  const line = messages[0].message.split('\n').find(value => /^[0-9A-F]{64}$/.test(value));
  assert.ok(line, 'The delivered email includes a confirmation code.');
  return line;
}

async function register(account, email) {
  assert.equal(await account('/signup', 202, { email, password: 'unverified-attacker-password' }), '');
  await account('/session', 401);
  await account('/login', 401, { email, password: 'unverified-attacker-password' });
  const code = await emailCode(email, 'Verify');
  await account('/password/reset', 400, { email, code, password });
  await account('/verify', 204, { email, code, password });
  await account('/verify', 400, { email, code, password });
  await account('/login', 200, { email, password });
}

assert.equal((await fetch(base + '/health/ready')).status, 200);
const owner = client();
const outsider = client();
const employee = client();
const employeeEmail = run + '+employee@example.test';
const ownerEmail = run + '+owner@example.test';
await owner('/organizations', 401);
await register(owner, ownerEmail);
await outsider('/signup', 202, { email: ownerEmail.toUpperCase() });
assert.equal((await messagesFor(ownerEmail, 'Verify')).length, 1);
await register(outsider, run + '+outsider@example.test');
await register(employee, employeeEmail);

const organization = await owner('/organizations', 200, { name: 'Test organization' });
const otherOrganization = await outsider('/organizations', 200, { name: 'Other organization' });
assert.equal(organization.role, 'Owner');
assert.deepEqual(await owner('/organizations', 200), [organization]);
assert.deepEqual(await outsider('/organizations', 200), [otherOrganization]);
assert.deepEqual(await employee('/organizations', 200), []);
const invitePath = '/organizations/' + organization.id + '/invitations';
await outsider(invitePath, 404, { email: employeeEmail });
assert.equal((await messagesFor(employeeEmail, 'invitation')).length, 0);
assert.equal(await owner(invitePath, 202, { email: employeeEmail }), '');
const code = await emailCode(employeeEmail, 'invitation');
await outsider('/invitations/accept', 404, { code });
const attempts = await Promise.allSettled([
  employee('/invitations/accept', 200, { code }),
  employee('/invitations/accept', 200, { code }),
]);
assert.equal(attempts.filter(result => result.status === 'fulfilled').length, 1);
assert.equal(attempts.find(result => result.status === 'rejected').reason.actual, 404);
assert.deepEqual(await employee('/organizations', 200), [{ ...organization, role: 'Employee' }]);
await employee(invitePath, 404, { email: ownerEmail });
await employee('/invitations/accept', 404, { code });

const staleSession = client();
await staleSession('/login', 200, { email: ownerEmail, password });
const recovery = client();
const unknown = run + '+unknown@example.test';
assert.equal(await recovery('/password/reset/request', 202, { email: unknown }), '');
assert.deepEqual(await messagesFor(unknown, 'Reset'), []);
assert.equal(await recovery('/password/reset/request', 202, { email: ownerEmail }), '');
const resetCode = await emailCode(ownerEmail, 'Reset');
const newPassword = 'phase-one-updated-password';
await recovery('/verify', 400, { email: ownerEmail, code: resetCode, password: newPassword });
await recovery('/password/reset', 204, { email: ownerEmail, code: resetCode, password: newPassword });
await recovery('/password/reset', 400, { email: ownerEmail, code: resetCode, password: newPassword });
await staleSession('/organizations', 401);
await owner('/login', 401, { email: ownerEmail, password });
await owner('/login', 200, { email: ownerEmail, password: newPassword });
assert.deepEqual(await owner('/organizations', 200), [organization]);
await owner('/logout', 204, {});
await owner('/organizations', 401);
console.log('PostgreSQL email verification, password reset, employee invitations, and tenant isolation passed.');
