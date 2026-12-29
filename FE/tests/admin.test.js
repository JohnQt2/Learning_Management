import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import {
  ADMIN_TABS,
  AUDIT_GROUPS,
  AUDIT_LABELS,
  auditQuery,
  buildRoute,
  bulkSummary,
  csvLine,
  parseRoute,
  routeForRole,
} from '../src/utils.js';

test('admin sections have their own address', () => {
  assert.deepEqual(parseRoute('#/admin/courses'), { view: 'admin', courseId: '', tab: 'courses' });
  assert.equal(parseRoute('#/admin/khong-co').tab, '');
  for (const tab of ADMIN_TABS.filter(t => t !== 'overview'))
    assert.equal(buildRoute(parseRoute(`#/admin/${tab}`)), `#/admin/${tab}`);
  assert.equal(buildRoute({ view: 'admin', tab: 'overview' }), '#/admin');
  assert.equal(routeForRole(parseRoute('#/admin/audit'), 'Lecturer').view, 'dashboard');
});

test('admin may open any course read-only', () => {
  const route = routeForRole(parseRoute('#/courses/7/participants'), 'Admin');
  assert.deepEqual([route.view, route.courseId, route.tab], ['courses', '7', 'participants']);
});

test('every audit action from the server has a Vietnamese label and a group', () => {
  const source = readFileSync(
    new URL('../../BE/Services/Core/LMS.Constants/LearningStatuses.cs', import.meta.url),
    'utf8'
  );
  const block = source.slice(source.indexOf('class AuditAction'));
  const actions = [...block.matchAll(/= "([A-Za-z]+\.[A-Za-z]+)"/g)].map(m => m[1]);
  assert.ok(actions.length >= 20);
  for (const action of actions) {
    assert.ok(AUDIT_LABELS[action], `thiếu nhãn cho ${action}`);
    assert.ok(
      AUDIT_GROUPS.some(([group]) => action.startsWith(group + '.')),
      `thiếu nhóm cho ${action}`
    );
  }
});

test('audit filters become a query string', () => {
  const q = auditQuery({ actor: ' gv01 ', action: 'Login.Failed', from: '2026-12-01', to: '' }, 2);
  assert.equal(q.get('actor'), 'gv01');
  assert.equal(q.get('action'), 'Login.Failed');
  assert.equal(q.get('from'), '2026-12-01');
  assert.equal(q.has('to'), false);
  assert.equal(q.get('page'), '2');
});

test('bulk result and CSV helpers', () => {
  assert.equal(bulkSummary([{ status: 'Done' }, { status: 'Done' }]), 'Đã xử lý 2 tài khoản.');
  assert.equal(
    bulkSummary([{ status: 'Done' }, { status: 'Skipped' }, { status: 'NotFound' }]),
    'Đã xử lý 1 tài khoản, bỏ qua 2.'
  );
  assert.equal(csvLine(['a"b', null, 3]), '"a""b","","3"');
});

test('forced password change and admin course view are wired in', () => {
  const main = readFileSync(new URL('../src/main.jsx', import.meta.url), 'utf8');
  assert.match(main, /mustChangePassword/);
  assert.match(main, /ForcePasswordChange/);
  const course = readFileSync(new URL('../src/pages/CourseHome.jsx', import.meta.url), 'utf8');
  assert.match(course, /role !== 'Admin'\) api\(`\/api\/courses\/\$\{courseId\}\/access`/);
  assert.match(course, /AdminActivitySummary/);
});

test('CSV không để nội dung người dùng nhập chạy như công thức Excel', () => {
  assert.equal(
    csvLine(['=1+1', '+84', '-5', '@SUM(A1)', 'Nguyễn "An"', null]),
    `"'=1+1","'+84","'-5","'@SUM(A1)","Nguyễn ""An""",""`
  );
});
