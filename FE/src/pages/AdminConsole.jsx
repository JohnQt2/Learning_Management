import React, { useEffect, useMemo, useState } from 'react';
import { api, downloadFile } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, useAction, useLoad } from '../shared.jsx';
import {
  apiTimestamp,
  AUDIT_GROUPS,
  AUDIT_LABELS,
  auditQuery,
  bulkSummary,
  csvLine,
  formatTime,
  ROLES,
} from '../utils.js';
import { AdminAccounts, AiUsage } from './AdminTools.jsx';
import { CategoryField } from './CategoryField.jsx';

// Trang quản trị hệ thống, chia theo mục như "Site administration" của Moodle:
// Tổng quan · Tài khoản · Khóa học · Nhóm chuyên môn · Nhật ký · Lượt gọi AI.
export const ADMIN_SECTIONS = [
  ['overview', 'Tổng quan'],
  ['users', 'Tài khoản'],
  ['courses', 'Khóa học'],
  ['categories', 'Nhóm chuyên môn'],
  ['audit', 'Nhật ký'],
  ['ai', 'Lượt gọi AI'],
];

function saveCsv(name, lines) {
  const blob = new Blob(['\ufeff' + lines.join('\r\n')], { type: 'text/csv;charset=utf-8' });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(blob);
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}

function lastSeen(value) {
  if (!value) return 'Chưa đăng nhập';
  const days = Math.floor((Date.now() - apiTimestamp(value)) / 86400000);
  if (days < 1) return 'Hôm nay';
  if (days < 30) return `${days} ngày trước`;
  return formatTime(value);
}

export function AdminConsole({ token, actorId, section, onSection, onOpenCourse }) {
  const current = ADMIN_SECTIONS.some(([key]) => key === section) ? section : 'overview';
  return (
    <div className="page admin-console">
      <h2 className="page-title">Quản trị hệ thống</h2>
      <nav className="secondary-nav admin-tabs" aria-label="Mục quản trị">
        {ADMIN_SECTIONS.map(([key, label]) => (
          <button
            key={key}
            className={current === key ? 'active' : ''}
            aria-current={current === key ? 'page' : undefined}
            onClick={() => onSection(key)}
          >
            {label}
          </button>
        ))}
      </nav>
      {current === 'overview' && <Overview token={token} onSection={onSection} />}
      {current === 'users' && <Users token={token} actorId={actorId} />}
      {current === 'courses' && <Courses token={token} onOpenCourse={onOpenCourse} />}
      {current === 'categories' && <Categories token={token} />}
      {current === 'audit' && <AuditLog token={token} />}
      {current === 'ai' && <AiUsage token={token} />}
    </div>
  );
}

// ---------- Tổng quan
function Overview({ token, onSection }) {
  const data = useLoad(signal => api('/api/admin/overview', { token, signal }), [token]);
  const o = data.data;
  const role = key => o?.roles.find(r => r.role === key)?.total ?? 0;
  const peak = o ? Math.max(1, ...o.logins7d.map(d => d.success + d.failed)) : 1;
  return (
    <LoadState resource={data}>
      {o && (
        <>
          <div className="stat-strip">
            <button className="stat" onClick={() => onSection('users')}>
              <span className="stat-value">{o.totalUsers}</span>
              <span className="stat-label">Tài khoản</span>
              <small>
                {role('Student')} sinh viên, {role('Lecturer')} giảng viên, {role('Admin')} quản trị
              </small>
            </button>
            <button className="stat" onClick={() => onSection('courses')}>
              <span className="stat-value">{o.activeCourses + o.hiddenCourses}</span>
              <span className="stat-label">Khóa học</span>
              <small>
                {o.activeCourses} đang mở, {o.hiddenCourses} đang ẩn, {o.deletedCourses} trong thùng rác
              </small>
            </button>
            <div className="stat">
              <span className="stat-value">{o.activeUsers7d}</span>
              <span className="stat-label">Người dùng hoạt động 7 ngày</span>
              <small>
                {o.activeStudents7d} sinh viên · {o.enrollments} lượt ghi danh
              </small>
            </div>
            <button className="stat" onClick={() => onSection('users')}>
              <span className="stat-value">{o.lockedUsers + o.mustChangePassword}</span>
              <span className="stat-label">Cần chú ý</span>
              <small>
                {o.lockedUsers} đang khóa, {o.mustChangePassword} chưa đổi mật khẩu tạm, {o.neverLoggedIn}{' '}
                chưa đăng nhập lần nào
              </small>
            </button>
          </div>
          <div className="two-columns">
            <Panel
              title="Đăng nhập 7 ngày gần nhất"
              subtitle="Cột đậm: thành công. Phần màu đỏ phía trên: thất bại."
            >
              <div className="login-chart" role="img" aria-label="Biểu đồ đăng nhập theo ngày">
                {o.logins7d.map(day => {
                  const label = day.date.slice(8, 10) + '/' + day.date.slice(5, 7);
                  return (
                    <div
                      className="login-day"
                      key={day.date}
                      title={`${label}: ${day.success} thành công, ${day.failed} thất bại`}
                    >
                      <div className="login-bar">
                        <span className="fail" style={{ height: `${(day.failed / peak) * 100}%` }} />
                        <span className="ok" style={{ height: `${(day.success / peak) * 100}%` }} />
                      </div>
                      <b>{day.success}</b>
                      {day.failed > 0 && <small className="fail-count">{day.failed} lỗi</small>}
                      <small>{label}</small>
                    </div>
                  );
                })}
              </div>
            </Panel>
            <Panel title="Thao tác gần đây">
              {o.recentActions.length ? (
                <ul className="audit-mini">
                  {o.recentActions.map(a => (
                    <li key={a.id}>
                      <span
                        className={`audit-dot ${a.action === 'Login.Failed' ? 'bad' : ''}`}
                        aria-hidden="true"
                      />
                      <div>
                        <b>{AUDIT_LABELS[a.action] || a.action}</b> <span className="muted">{a.detail}</span>
                        <small>
                          {a.actorName || 'Không xác định'} · {formatTime(a.at)}
                        </small>
                      </div>
                    </li>
                  ))}
                </ul>
              ) : (
                <Empty>Chưa có thao tác nào.</Empty>
              )}
              <button className="btn outline" onClick={() => onSection('audit')}>
                Xem toàn bộ nhật ký
              </button>
            </Panel>
          </div>
        </>
      )}
    </LoadState>
  );
}

// ---------- Tài khoản
const USER_PAGE = 25;
function Users({ token, actorId }) {
  const [draft, setDraft] = useState({ search: '', role: '', isLocked: '' });
  const [filters, setFilters] = useState(draft);
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState(() => new Set());
  const [editing, setEditing] = useState(null);
  const [passwords, setPasswords] = useState(null);
  const [adding, setAdding] = useState(false);
  const [version, setVersion] = useState(0);
  const query = useMemo(() => {
    const q = new URLSearchParams({ page: String(page), pageSize: String(USER_PAGE) });
    Object.entries(filters).forEach(([key, value]) => value !== '' && q.set(key, value));
    return q;
  }, [filters, page]);
  const users = useLoad(
    signal => api(`/api/admin/users?${query}`, { token, signal }),
    [token, String(query), version]
  );
  const action = useAction();
  const items = users.data?.items || [];
  const pages = Math.max(1, Math.ceil((users.data?.total || 0) / USER_PAGE));
  const selectable = items.filter(u => u.id !== actorId);
  const allChecked = selectable.length > 0 && selectable.every(u => selected.has(u.id));
  const toggle = id => {
    const next = new Set(selected);
    next.has(id) ? next.delete(id) : next.add(id);
    setSelected(next);
  };
  const reload = () => setVersion(v => v + 1);

  async function bulk(kind) {
    const ids = [...selected];
    if (!ids.length) return;
    const verb = { lock: 'Khóa', unlock: 'Mở khóa', 'reset-password': 'Đặt lại mật khẩu cho' }[kind];
    if (
      kind !== 'unlock' &&
      !window.confirm(
        `${verb} ${ids.length} tài khoản đã chọn? Các phiên đăng nhập hiện tại của họ sẽ kết thúc.` +
          (kind === 'reset-password'
            ? ' Mỗi người nhận một mật khẩu tạm và phải đổi ở lần đăng nhập sau.'
            : '')
      )
    )
      return;
    const result = await action.run(
      () => api('/api/admin/users/bulk', { token, method: 'POST', body: { userIds: ids, action: kind } }),
      bulkSummary
    );
    if (result.ok) {
      if (kind === 'reset-password') setPasswords(result.data.filter(r => r.temporaryPassword));
      setSelected(new Set());
      reload();
    }
  }
  async function single(user, kind) {
    if (
      kind === 'reset-password' &&
      !window.confirm(`Đặt lại mật khẩu cho ${user.username}? Mật khẩu cũ hết hiệu lực.`)
    )
      return;
    const result = await action.run(
      async () => {
        if (kind === 'reset-password') {
          const r = await api(`/api/admin/users/${user.id}/reset-password`, { token, method: 'POST' });
          return [{ userId: r.userId, username: r.username, temporaryPassword: r.temporaryPassword }];
        }
        await api(`/api/admin/users/${user.id}/lock`, {
          token,
          method: 'PATCH',
          body: { isLocked: !user.isLocked },
        });
        return null;
      },
      kind === 'reset-password'
        ? 'Đã đặt lại mật khẩu.'
        : user.isLocked
          ? 'Đã mở khóa tài khoản.'
          : 'Đã khóa tài khoản.'
    );
    if (result.ok) {
      if (result.data) setPasswords(result.data);
      reload();
    }
  }
  function exportSelected() {
    const rows = items.filter(u => selected.has(u.id));
    saveCsv('tai-khoan-da-chon.csv', [
      csvLine(['Id', 'Username', 'FullName', 'Email', 'Role', 'Locked', 'MustChangePassword', 'LastLoginAt']),
      ...rows.map(u =>
        csvLine([
          u.id,
          u.username,
          u.fullName,
          u.email,
          u.role,
          u.isLocked ? 'yes' : 'no',
          u.mustChangePassword ? 'yes' : 'no',
          u.lastLoginAt || '',
        ])
      ),
    ]);
  }
  async function exportAll() {
    const q = new URLSearchParams();
    Object.entries(filters).forEach(([key, value]) => value !== '' && q.set(key, value));
    await action.run(() => downloadFile(`/api/admin/users/export?${q}`, token, 'tai-khoan.csv'));
  }

  return (
    <>
      <Notice {...action} />
      {passwords?.length > 0 && (
        <Panel
          title="Mật khẩu tạm vừa cấp"
          subtitle="Chỉ hiện một lần. Gửi riêng cho từng người; họ phải đổi mật khẩu ở lần đăng nhập sau."
        >
          <table className="participants-table compact">
            <tbody>
              {passwords.map(p => (
                <tr key={p.userId}>
                  <td>{p.username}</td>
                  <td>
                    <code className="temporary-password">{p.temporaryPassword}</code>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="actions section-gap">
            <button
              className="btn outline"
              onClick={() =>
                saveCsv('mat-khau-tam.csv', [
                  csvLine(['Username', 'TemporaryPassword']),
                  ...passwords.map(p => csvLine([p.username, p.temporaryPassword])),
                ])
              }
            >
              Tải CSV mật khẩu tạm
            </button>
            <button className="btn outline" onClick={() => setPasswords(null)}>
              Đã gửi, ẩn đi
            </button>
          </div>
        </Panel>
      )}
      <div className="page-head">
        <form
          className="toolbar"
          onSubmit={event => {
            event.preventDefault();
            setFilters({ ...draft, search: draft.search.trim() });
            setPage(1);
            setSelected(new Set());
          }}
        >
          <input
            type="search"
            aria-label="Tìm tài khoản"
            placeholder="Tìm tên, username, email"
            maxLength={150}
            value={draft.search}
            onChange={e => setDraft({ ...draft, search: e.target.value })}
          />
          <select
            aria-label="Vai trò"
            value={draft.role}
            onChange={e => setDraft({ ...draft, role: e.target.value })}
          >
            <option value="">Mọi vai trò</option>
            {Object.entries(ROLES).map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </select>
          <select
            aria-label="Trạng thái"
            value={draft.isLocked}
            onChange={e => setDraft({ ...draft, isLocked: e.target.value })}
          >
            <option value="">Mọi trạng thái</option>
            <option value="false">Hoạt động</option>
            <option value="true">Đã khóa</option>
          </select>
          <button className="btn outline">Lọc</button>
        </form>
        <button className="btn primary" onClick={() => setAdding(!adding)}>
          {adding ? 'Đóng phần thêm tài khoản' : 'Thêm tài khoản'}
        </button>
      </div>
      {adding && <AdminAccounts token={token} onChange={reload} />}
      <div className={`bulk-bar ${selected.size ? 'on' : ''}`} aria-live="polite">
        <span>
          {selected.size ? `Đã chọn ${selected.size} tài khoản` : 'Chọn tài khoản để thao tác hàng loạt'}
        </span>
        <button className="btn outline" disabled={!selected.size || action.busy} onClick={() => bulk('lock')}>
          Khóa
        </button>
        <button
          className="btn outline"
          disabled={!selected.size || action.busy}
          onClick={() => bulk('unlock')}
        >
          Mở khóa
        </button>
        <button
          className="btn outline"
          disabled={!selected.size || action.busy}
          onClick={() => bulk('reset-password')}
        >
          Đặt lại mật khẩu
        </button>
        <button className="btn outline" disabled={!selected.size} onClick={exportSelected}>
          Xuất CSV đã chọn
        </button>
        <button className="btn outline push" disabled={action.busy} onClick={exportAll}>
          Xuất CSV theo bộ lọc
        </button>
      </div>
      <LoadState resource={users}>
        {users.data && (
          <>
            <p className="found">{users.data.total} tài khoản</p>
            <div className="table-scroll">
              <table className="participants-table">
                <thead>
                  <tr>
                    <th className="check">
                      <input
                        type="checkbox"
                        aria-label="Chọn tất cả trên trang"
                        checked={allChecked}
                        onChange={event => {
                          const next = new Set(selected);
                          selectable.forEach(u =>
                            event.target.checked ? next.add(u.id) : next.delete(u.id)
                          );
                          setSelected(next);
                        }}
                      />
                    </th>
                    <th>Họ tên</th>
                    <th>Email</th>
                    <th>Vai trò</th>
                    <th>Trạng thái</th>
                    <th>Đăng nhập gần nhất</th>
                    <th aria-label="Thao tác" />
                  </tr>
                </thead>
                <tbody>
                  {items.map(user => (
                    <tr key={user.id} className={user.id === actorId ? 'me' : ''}>
                      <td className="check">
                        <input
                          type="checkbox"
                          aria-label={`Chọn ${user.username}`}
                          disabled={user.id === actorId}
                          checked={selected.has(user.id)}
                          onChange={() => toggle(user.id)}
                        />
                      </td>
                      <td>
                        <b>{user.fullName}</b>
                        <small className="sub">{user.username}</small>
                      </td>
                      <td>{user.email || <span className="muted">—</span>}</td>
                      <td>{ROLES[user.role] || user.role}</td>
                      <td>
                        {user.isLocked ? (
                          <span className="state-flag bad">Đã khóa</span>
                        ) : user.mustChangePassword ? (
                          <span className="state-flag">Chờ đổi mật khẩu</span>
                        ) : (
                          <span className="state-flag ok">Hoạt động</span>
                        )}
                      </td>
                      <td>{lastSeen(user.lastLoginAt)}</td>
                      <td className="row-actions">
                        <button className="link-button" onClick={() => setEditing(user)}>
                          Sửa
                        </button>
                        {user.id !== actorId && (
                          <>
                            <button
                              className="link-button"
                              disabled={action.busy}
                              onClick={() => single(user, 'lock')}
                            >
                              {user.isLocked ? 'Mở khóa' : 'Khóa'}
                            </button>
                            <button
                              className="link-button"
                              disabled={action.busy}
                              onClick={() => single(user, 'reset-password')}
                            >
                              Đặt lại mật khẩu
                            </button>
                          </>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!items.length && <Empty>Không có tài khoản khớp bộ lọc.</Empty>}
            </div>
            <Pager page={page} pages={pages} onPage={p => setPage(p)} />
          </>
        )}
      </LoadState>
      {editing && (
        <EditUser
          token={token}
          user={editing}
          self={editing.id === actorId}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setEditing(null);
            reload();
          }}
        />
      )}
    </>
  );
}

function Pager({ page, pages, onPage }) {
  if (pages <= 1) return null;
  return (
    <div className="pagination">
      <button className="btn outline" disabled={page <= 1} onClick={() => onPage(page - 1)}>
        Trang trước
      </button>
      <span>
        Trang {page} / {pages}
      </span>
      <button className="btn outline" disabled={page >= pages} onClick={() => onPage(page + 1)}>
        Trang sau
      </button>
    </div>
  );
}

function Modal({ title, onClose, children }) {
  useEffect(() => {
    const key = event => event.key === 'Escape' && onClose();
    window.addEventListener('keydown', key);
    return () => window.removeEventListener('keydown', key);
  }, [onClose]);
  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div
        className="modal"
        role="dialog"
        aria-modal="true"
        aria-label={title}
        onClick={e => e.stopPropagation()}
      >
        <div className="modal-head">
          <h3>{title}</h3>
          <button className="btn outline" onClick={onClose}>
            Đóng
          </button>
        </div>
        <div className="modal-body">{children}</div>
      </div>
    </div>
  );
}

function EditUser({ token, user, self, onClose, onSaved }) {
  const [form, setForm] = useState({ fullName: user.fullName, email: user.email || '', role: user.role });
  const action = useAction();
  async function save(event) {
    event.preventDefault();
    const result = await action.run(() =>
      api(`/api/admin/users/${user.id}`, {
        token,
        method: 'PUT',
        body: { fullName: form.fullName.trim(), email: form.email.trim() || null, role: form.role },
      })
    );
    if (result.ok) onSaved();
  }
  const roleLocked = self || user.role === 'Admin';
  return (
    <Modal title={`Sửa tài khoản ${user.username}`} onClose={onClose}>
      <Notice {...action} />
      <form onSubmit={save}>
        <fieldset className="stack" disabled={action.busy}>
          <Field label="Họ tên">
            <input
              required
              minLength={2}
              maxLength={100}
              value={form.fullName}
              onChange={e => setForm({ ...form, fullName: e.target.value })}
            />
          </Field>
          <Field label="Email">
            <input
              type="email"
              maxLength={254}
              value={form.email}
              onChange={e => setForm({ ...form, email: e.target.value })}
            />
          </Field>
          <Field label="Vai trò">
            <select
              value={form.role}
              disabled={roleLocked}
              onChange={e => setForm({ ...form, role: e.target.value })}
            >
              {roleLocked && <option value={user.role}>{ROLES[user.role]}</option>}
              {!roleLocked && (
                <>
                  <option value="Student">Sinh viên</option>
                  <option value="Lecturer">Giảng viên</option>
                </>
              )}
            </select>
          </Field>
          {!roleLocked && form.role !== user.role && (
            <p className="muted small">
              Đổi vai trò làm người này phải đăng nhập lại. Giảng viên còn phụ trách khóa học hoặc sinh viên
              còn ghi danh thì cần chuyển khóa học / gỡ ghi danh trước.
            </p>
          )}
          <div className="actions">
            <button className="btn primary">Lưu thay đổi</button>
            <button type="button" className="btn outline" onClick={onClose}>
              Hủy
            </button>
          </div>
        </fieldset>
      </form>
    </Modal>
  );
}

// ---------- Khóa học toàn hệ thống
const COURSE_STATES = [
  ['active', 'Đang dùng (mở + ẩn)'],
  ['visible', 'Đang mở'],
  ['hidden', 'Đang ẩn'],
  ['deleted', 'Thùng rác'],
];
function useLecturers(token) {
  return useLoad(
    signal =>
      api('/api/admin/users?role=Lecturer&isLocked=false&pageSize=100', { token, signal }).then(r => r.items),
    [token]
  );
}

function Courses({ token, onOpenCourse }) {
  const [draft, setDraft] = useState({ search: '', category: '', state: 'active' });
  const [filters, setFilters] = useState(draft);
  const [page, setPage] = useState(1);
  const [version, setVersion] = useState(0);
  const [dialog, setDialog] = useState(null);
  const categories = useLoad(signal => api('/api/course-categories', { token, signal }), [token]);
  const lecturers = useLecturers(token);
  const query = new URLSearchParams({ page: String(page), pageSize: '20', state: filters.state });
  if (filters.search) query.set('search', filters.search);
  if (filters.category) query.set('category', filters.category);
  const courses = useLoad(
    signal => api(`/api/admin/courses?${query}`, { token, signal }),
    [token, String(query), version]
  );
  const action = useAction();
  const reload = () => setVersion(v => v + 1);
  const close = () => setDialog(null);
  async function visibility(course) {
    const result = await action.run(
      () =>
        api(`/api/admin/courses/${course.id}/visibility`, {
          token,
          method: 'PUT',
          body: { isHidden: !course.isHidden },
        }),
      course.isHidden
        ? `Đã hiện ${course.code} cho sinh viên.`
        : `Đã ẩn ${course.code}: sinh viên không thấy khóa học này nữa.`
    );
    if (result.ok) reload();
  }
  async function restore(course) {
    const result = await action.run(
      () => api(`/api/admin/courses/${course.id}/restore`, { token, method: 'POST' }),
      `Đã khôi phục ${course.code}.`
    );
    if (result.ok) reload();
  }
  const items = courses.data?.items || [];
  return (
    <>
      <Notice {...action} />
      <div className="page-head">
        <form
          className="toolbar"
          onSubmit={event => {
            event.preventDefault();
            setFilters({ ...draft, search: draft.search.trim() });
            setPage(1);
          }}
        >
          <input
            type="search"
            aria-label="Tìm khóa học"
            placeholder="Mã, tên khóa học hoặc giảng viên"
            maxLength={150}
            value={draft.search}
            onChange={e => setDraft({ ...draft, search: e.target.value })}
          />
          <select
            aria-label="Nhóm chuyên môn"
            value={draft.category}
            onChange={e => setDraft({ ...draft, category: e.target.value })}
          >
            <option value="">Mọi nhóm chuyên môn</option>
            {(categories.data || []).map(c => (
              <option key={c.id} value={c.name}>
                {c.name}
              </option>
            ))}
          </select>
          <select
            aria-label="Trạng thái"
            value={draft.state}
            onChange={e => setDraft({ ...draft, state: e.target.value })}
          >
            {COURSE_STATES.map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </select>
          <button className="btn outline">Lọc</button>
        </form>
        <button className="btn primary" onClick={() => setDialog({ kind: 'create' })}>
          Tạo khóa học
        </button>
      </div>
      <LoadState resource={courses}>
        {courses.data && (
          <>
            <p className="found">{courses.data.total} khóa học</p>
            <div className="table-scroll">
              <table className="participants-table admin-table">
                <thead>
                  <tr>
                    <th>Khóa học</th>
                    <th>Nhóm chuyên môn / học kỳ</th>
                    <th>Giảng viên</th>
                    <th>Học viên</th>
                    <th>Trạng thái</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {items.map(course => (
                    <tr key={course.id}>
                      <td>
                        <b>{course.title}</b>
                        <small className="sub">{course.code}</small>
                      </td>
                      <td>
                        {course.category || <span className="muted">Chưa phân nhóm</span>}
                        {course.semester && <small className="sub">{course.semester}</small>}
                      </td>
                      <td>
                        {course.lecturerName}
                        <small className="sub">{course.lecturerUsername}</small>
                      </td>
                      <td>{course.enrollmentCount}</td>
                      <td>
                        {course.deletedAt ? (
                          <span className="state-flag bad">Đã xóa {formatTime(course.deletedAt)}</span>
                        ) : course.isHidden ? (
                          <span className="state-flag">Đang ẩn</span>
                        ) : (
                          <span className="state-flag ok">Đang mở</span>
                        )}
                      </td>
                      <td className="row-actions">
                        {course.deletedAt ? (
                          <button
                            className="link-button"
                            disabled={action.busy}
                            onClick={() => restore(course)}
                          >
                            Khôi phục
                          </button>
                        ) : (
                          <>
                            <button className="link-button" onClick={() => onOpenCourse(course.id)}>
                              Mở xem
                            </button>
                            <button
                              className="link-button"
                              title="Sửa thông tin, đổi giảng viên phụ trách"
                              onClick={() => setDialog({ kind: 'edit', course })}
                            >
                              Sửa
                            </button>
                            <button
                              className="link-button"
                              onClick={() => setDialog({ kind: 'enrol', course })}
                            >
                              Ghi danh
                            </button>
                            <button
                              className="link-button"
                              disabled={action.busy}
                              onClick={() => visibility(course)}
                            >
                              {course.isHidden ? 'Hiện' : 'Ẩn'}
                            </button>
                            <button
                              className="link-button danger"
                              onClick={() => setDialog({ kind: 'delete', course })}
                            >
                              Xóa
                            </button>
                          </>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!items.length && (
                <Empty>
                  {filters.state === 'deleted' ? 'Thùng rác trống.' : 'Không có khóa học khớp bộ lọc.'}
                </Empty>
              )}
            </div>
            <Pager page={page} pages={Math.max(1, Math.ceil(courses.data.total / 20))} onPage={setPage} />
          </>
        )}
      </LoadState>
      {dialog?.kind === 'create' && (
        <CourseForm
          token={token}
          lecturers={lecturers}
          onClose={close}
          onSaved={() => {
            close();
            reload();
          }}
        />
      )}
      {dialog?.kind === 'edit' && (
        <CourseForm
          token={token}
          lecturers={lecturers}
          course={dialog.course}
          onClose={close}
          onSaved={() => {
            close();
            reload();
          }}
        />
      )}
      {dialog?.kind === 'enrol' && (
        <Enrolment token={token} course={dialog.course} onClose={close} onChange={reload} />
      )}
      {dialog?.kind === 'delete' && (
        <DeleteCourse
          token={token}
          course={dialog.course}
          onClose={close}
          onDeleted={() => {
            close();
            reload();
          }}
        />
      )}
    </>
  );
}

function CourseForm({ token, lecturers, course, onClose, onSaved }) {
  const editing = Boolean(course);
  const [form, setForm] = useState({
    code: course?.code || '',
    title: course?.title || '',
    lecturerId: course ? String(course.lecturerId) : '',
    category: course?.category || '',
    semester: course?.semester || 'HK1 2026-2027',
    description: course?.description || '',
    isHidden: false,
  });
  const action = useAction();
  const list = lecturers.data || [];
  const currentMissing = course && !list.some(l => l.id === course.lecturerId);
  async function save(event) {
    event.preventDefault();
    const result = await action.run(() => {
      if (!form.lecturerId) throw new Error('Chọn giảng viên phụ trách.');
      const body = {
        title: form.title.trim(),
        lecturerId: Number(form.lecturerId),
        description: form.description.trim(),
        category: form.category,
        semester: form.semester.trim(),
      };
      return editing
        ? api(`/api/admin/courses/${course.id}`, { token, method: 'PUT', body })
        : api('/api/admin/courses', {
            token,
            method: 'POST',
            body: { ...body, code: form.code.trim(), isHidden: form.isHidden },
          });
    });
    if (result.ok) onSaved(result.data);
  }
  return (
    <Modal title={editing ? `Sửa khóa học ${course.code}` : 'Tạo khóa học'} onClose={onClose}>
      <Notice {...action} />
      <form onSubmit={save}>
        <fieldset className="formgrid" disabled={action.busy}>
          <Field label={editing ? 'Mã khóa học (không đổi được)' : 'Mã khóa học'}>
            <input
              required
              maxLength={30}
              disabled={editing}
              placeholder="VD: CSDL-68CS1"
              value={form.code}
              onChange={e => setForm({ ...form, code: e.target.value })}
            />
          </Field>
          <Field label="Tên khóa học">
            <input
              required
              maxLength={150}
              value={form.title}
              onChange={e => setForm({ ...form, title: e.target.value })}
            />
          </Field>
          <Field label="Giảng viên phụ trách">
            <select
              required
              value={form.lecturerId}
              onChange={e => setForm({ ...form, lecturerId: e.target.value })}
            >
              <option value="">{lecturers.loading ? 'Đang tải…' : 'Chọn giảng viên'}</option>
              {currentMissing && <option value={course.lecturerId}>{course.lecturerName} (hiện tại)</option>}
              {list.map(l => (
                <option key={l.id} value={l.id}>
                  {l.fullName} ({l.username})
                </option>
              ))}
            </select>
          </Field>
          <CategoryField
            token={token}
            value={form.category}
            onChange={category => setForm({ ...form, category })}
          />
          <Field label="Học kỳ">
            <input
              maxLength={40}
              value={form.semester}
              onChange={e => setForm({ ...form, semester: e.target.value })}
            />
          </Field>
          <Field label="Mô tả">
            <textarea
              rows={3}
              maxLength={2000}
              value={form.description}
              onChange={e => setForm({ ...form, description: e.target.value })}
            />
          </Field>
          {!editing && (
            <label className="check-line">
              <input
                type="checkbox"
                checked={form.isHidden}
                onChange={e => setForm({ ...form, isHidden: e.target.checked })}
              />
              Tạo ở trạng thái ẩn (giảng viên chuẩn bị nội dung trước khi mở cho sinh viên)
            </label>
          )}
          {editing && String(course.lecturerId) !== form.lecturerId && form.lecturerId && (
            <p className="muted small">
              Giảng viên mới nhận toàn bộ nội dung, bài nộp và điểm của khóa; giảng viên cũ không còn thấy
              khóa học này.
            </p>
          )}
          <div className="actions">
            <button className="btn primary">{editing ? 'Lưu thay đổi' : 'Tạo khóa học'}</button>
            <button type="button" className="btn outline" onClick={onClose}>
              Hủy
            </button>
          </div>
        </fieldset>
      </form>
    </Modal>
  );
}

export const ENROL_STATUS = {
  Enrolled: 'Đã ghi danh',
  AlreadyEnrolled: 'Đã có trong khóa',
  NotFound: 'Không tìm thấy',
  NotStudent: 'Không phải sinh viên',
  Locked: 'Tài khoản đang khóa',
};

function Enrolment({ token, course, onClose, onChange }) {
  const students = useLoad(
    signal => api(`/api/admin/courses/${course.id}/students`, { token, signal }),
    [token, course.id]
  );
  const [text, setText] = useState('');
  const [rows, setRows] = useState(null);
  const action = useAction();
  async function enrol(event) {
    event.preventDefault();
    const identifiers = text
      .split(/[\n,;]+/)
      .map(x => x.trim())
      .filter(Boolean);
    const result = await action.run(async () => {
      if (!identifiers.length) throw new Error('Nhập ít nhất một username hoặc email.');
      return api(`/api/admin/courses/${course.id}/enrollments`, {
        token,
        method: 'POST',
        body: { identifiers },
      });
    });
    if (result.ok) {
      setRows(result.data);
      setText('');
      students.reload();
      onChange();
    }
  }
  async function remove(student) {
    if (!window.confirm(`Gỡ ${student.fullName} khỏi ${course.code}? Bài nộp và điểm cũ vẫn được giữ.`))
      return;
    const result = await action.run(
      () =>
        api(`/api/admin/courses/${course.id}/enrollments/${student.studentId}`, { token, method: 'DELETE' }),
      `Đã gỡ ${student.username}.`
    );
    if (result.ok) {
      students.reload();
      onChange();
    }
  }
  return (
    <Modal title={`Ghi danh · ${course.code}`} onClose={onClose}>
      <Notice {...action} />
      <form onSubmit={enrol} className="stack">
        <Field label="Thêm học viên: mỗi dòng một username hoặc email (dán được từ Excel)">
          <textarea
            rows={4}
            value={text}
            onChange={e => setText(e.target.value)}
            placeholder={'sv001\nsv002@huce.edu.vn'}
          />
        </Field>
        <div className="actions">
          <button className="btn primary" disabled={action.busy}>
            Ghi danh
          </button>
        </div>
      </form>
      {rows && (
        <ul className="enrol-result">
          {rows.map((row, i) => (
            <li key={i} className={row.status === 'Enrolled' ? 'ok' : 'skip'}>
              <b>{row.identifier}</b> {ENROL_STATUS[row.status] || row.status}
              {row.fullName && <span className="muted"> · {row.fullName}</span>}
            </li>
          ))}
        </ul>
      )}
      <h4 className="section-gap">Học viên hiện có</h4>
      <LoadState resource={students}>
        {students.data &&
          (students.data.length ? (
            <table className="participants-table compact">
              <tbody>
                {students.data.map(s => (
                  <tr key={s.studentId}>
                    <td>
                      <b>{s.fullName}</b>
                      <small className="sub">
                        {s.username}
                        {s.email ? ` · ${s.email}` : ''}
                      </small>
                    </td>
                    <td>Ghi danh {formatTime(s.enrolledAt)}</td>
                    <td className="row-actions">
                      <button className="link-button danger" disabled={action.busy} onClick={() => remove(s)}>
                        Gỡ ghi danh
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : (
            <Empty>Chưa có học viên.</Empty>
          ))}
      </LoadState>
    </Modal>
  );
}

function DeleteCourse({ token, course, onClose, onDeleted }) {
  const [code, setCode] = useState('');
  const action = useAction();
  const match = code.trim().toUpperCase() === course.code.toUpperCase();
  async function remove(event) {
    event.preventDefault();
    const result = await action.run(() =>
      api(`/api/admin/courses/${course.id}/delete`, {
        token,
        method: 'POST',
        body: { confirmCode: code.trim() },
      })
    );
    if (result.ok) onDeleted();
  }
  return (
    <Modal title={`Xóa khóa học ${course.code}`} onClose={onClose}>
      <Notice {...action} />
      <p>
        <b>{course.title}</b> có {course.enrollmentCount} học viên. Sau khi xóa, giảng viên và sinh viên không
        còn thấy khóa học. Dữ liệu được giữ trong thùng rác và quản trị viên có thể khôi phục.
      </p>
      <form onSubmit={remove} className="stack">
        <Field label={`Nhập mã khóa học "${course.code}" để xác nhận`}>
          <input autoFocus value={code} onChange={e => setCode(e.target.value)} />
        </Field>
        <div className="actions">
          <button className="btn danger" disabled={!match || action.busy}>
            Xóa khóa học
          </button>
          <button type="button" className="btn outline" onClick={onClose}>
            Hủy
          </button>
        </div>
      </form>
    </Modal>
  );
}

// ---------- Nhóm chuyên môn
function Categories({ token }) {
  const list = useLoad(signal => api('/api/course-categories', { token, signal }), [token]);
  const [form, setForm] = useState({ name: '', description: '' });
  const [editing, setEditing] = useState(null);
  const action = useAction();
  async function create(event) {
    event.preventDefault();
    const result = await action.run(
      () =>
        api('/api/course-categories', {
          token,
          method: 'POST',
          body: { name: form.name.trim(), description: form.description.trim() },
        }),
      'Đã thêm nhóm chuyên môn.'
    );
    if (result.ok) {
      setForm({ name: '', description: '' });
      list.reload();
    }
  }
  async function save(event) {
    event.preventDefault();
    const result = await action.run(
      () =>
        api(`/api/course-categories/${editing.id}`, {
          token,
          method: 'PUT',
          body: {
            name: editing.name.trim(),
            description: editing.description.trim(),
            sortOrder: editing.sortOrder,
          },
        }),
      'Đã lưu nhóm chuyên môn. Các khóa học thuộc nhóm được cập nhật theo tên mới.'
    );
    if (result.ok) {
      setEditing(null);
      list.reload();
    }
  }
  async function move(item, direction) {
    const items = list.data;
    const index = items.findIndex(c => c.id === item.id);
    const other = items[index + direction];
    if (!other) return;
    await action.run(async () => {
      await api(`/api/course-categories/${item.id}`, {
        token,
        method: 'PUT',
        body: { name: item.name, description: item.description, sortOrder: other.sortOrder },
      });
      await api(`/api/course-categories/${other.id}`, {
        token,
        method: 'PUT',
        body: { name: other.name, description: other.description, sortOrder: item.sortOrder },
      });
    });
    list.reload();
  }
  async function remove(item) {
    if (!window.confirm(`Xóa nhóm "${item.name}"?`)) return;
    const result = await action.run(
      () => api(`/api/course-categories/${item.id}`, { token, method: 'DELETE' }),
      'Đã xóa nhóm chuyên môn.'
    );
    if (result.ok) list.reload();
  }
  return (
    <div className="two-columns wide-left">
      <Panel
        title="Danh mục nhóm chuyên môn"
        subtitle="Giảng viên chọn nhóm từ danh sách này khi tạo khóa học. Nhóm còn khóa học thì không xóa được."
      >
        <Notice {...action} />
        <LoadState resource={list}>
          {list.data &&
            (list.data.length ? (
              <ol className="category-admin">
                {list.data.map((item, index) => (
                  <li key={item.id}>
                    {editing?.id === item.id ? (
                      <form onSubmit={save} className="category-edit">
                        <input
                          required
                          aria-label="Tên nhóm"
                          maxLength={150}
                          value={editing.name}
                          onChange={e => setEditing({ ...editing, name: e.target.value })}
                        />
                        <input
                          aria-label="Mô tả"
                          maxLength={500}
                          placeholder="Mô tả (không bắt buộc)"
                          value={editing.description}
                          onChange={e => setEditing({ ...editing, description: e.target.value })}
                        />
                        <button className="btn primary" disabled={action.busy}>
                          Lưu
                        </button>
                        <button type="button" className="btn outline" onClick={() => setEditing(null)}>
                          Hủy
                        </button>
                      </form>
                    ) : (
                      <>
                        <div>
                          <b>{item.name}</b>
                          {item.description && <small className="sub">{item.description}</small>}
                        </div>
                        <span className="count">{item.courseCount} khóa học</span>
                        <span className="row-actions">
                          <button
                            className="link-button"
                            disabled={index === 0 || action.busy}
                            onClick={() => move(item, -1)}
                          >
                            Lên
                          </button>
                          <button
                            className="link-button"
                            disabled={index === list.data.length - 1 || action.busy}
                            onClick={() => move(item, 1)}
                          >
                            Xuống
                          </button>
                          <button className="link-button" onClick={() => setEditing({ ...item })}>
                            Sửa
                          </button>
                          <button
                            className="link-button danger"
                            disabled={item.courseCount > 0 || action.busy}
                            title={
                              item.courseCount > 0 ? 'Chuyển các khóa học sang nhóm khác trước' : undefined
                            }
                            onClick={() => remove(item)}
                          >
                            Xóa
                          </button>
                        </span>
                      </>
                    )}
                  </li>
                ))}
              </ol>
            ) : (
              <Empty>
                Chưa có nhóm nào. Khi danh mục trống, giảng viên được gõ tự do tên nhóm chuyên môn.
              </Empty>
            ))}
        </LoadState>
      </Panel>
      <Panel title="Thêm nhóm chuyên môn">
        <form onSubmit={create}>
          <fieldset className="stack" disabled={action.busy}>
            <Field label="Tên nhóm">
              <input
                required
                minLength={2}
                maxLength={150}
                placeholder="VD: Nhóm chuyên môn Kỹ thuật phần mềm"
                value={form.name}
                onChange={e => setForm({ ...form, name: e.target.value })}
              />
            </Field>
            <Field label="Mô tả (không bắt buộc)">
              <textarea
                rows={2}
                maxLength={500}
                value={form.description}
                onChange={e => setForm({ ...form, description: e.target.value })}
              />
            </Field>
            <button className="btn primary">Thêm nhóm</button>
          </fieldset>
        </form>
      </Panel>
    </div>
  );
}

// ---------- Nhật ký hệ thống
function AuditLog({ token }) {
  const empty = { actor: '', action: '', from: '', to: '' };
  const [draft, setDraft] = useState(empty);
  const [filters, setFilters] = useState(empty);
  const [page, setPage] = useState(1);
  const query = auditQuery(filters, page);
  const logs = useLoad(signal => api(`/api/admin/audit?${query}`, { token, signal }), [token, String(query)]);
  const data = logs.data;
  function exportCsv() {
    saveCsv('nhat-ky.csv', [
      csvLine(['Thời gian', 'Người thực hiện', 'Thao tác', 'Đối tượng', 'Chi tiết']),
      ...(data?.items || []).map(a =>
        csvLine([
          formatTime(a.at),
          a.actorName,
          AUDIT_LABELS[a.action] || a.action,
          `${a.targetType} ${a.targetId ?? ''}`.trim(),
          a.detail,
        ])
      ),
    ]);
  }
  return (
    <>
      <form
        className="toolbar audit-filters"
        onSubmit={event => {
          event.preventDefault();
          setFilters(draft);
          setPage(1);
        }}
      >
        <input
          type="search"
          aria-label="Người thực hiện"
          placeholder="Người thực hiện hoặc nội dung"
          maxLength={100}
          value={draft.actor}
          onChange={e => setDraft({ ...draft, actor: e.target.value })}
        />
        <select
          aria-label="Loại thao tác"
          value={draft.action}
          onChange={e => setDraft({ ...draft, action: e.target.value })}
        >
          <option value="">Mọi thao tác</option>
          {AUDIT_GROUPS.map(([group, label]) => (
            <optgroup key={group} label={label}>
              <option value={group}>Tất cả: {label.toLowerCase()}</option>
              {Object.entries(AUDIT_LABELS)
                .filter(([key]) => key.startsWith(group + '.'))
                .map(([key, text]) => (
                  <option key={key} value={key}>
                    {text}
                  </option>
                ))}
            </optgroup>
          ))}
        </select>
        <label className="inline-field">
          Từ
          <input
            type="date"
            value={draft.from}
            onChange={e => setDraft({ ...draft, from: e.target.value })}
          />
        </label>
        <label className="inline-field">
          Đến
          <input type="date" value={draft.to} onChange={e => setDraft({ ...draft, to: e.target.value })} />
        </label>
        <button className="btn outline">Lọc</button>
        <button
          type="button"
          className="btn outline"
          onClick={() => {
            setDraft(empty);
            setFilters(empty);
            setPage(1);
          }}
        >
          Xóa lọc
        </button>
      </form>
      <LoadState resource={logs}>
        {data && (
          <>
            <div className="page-head">
              <p className="found">{data.total} dòng nhật ký (lọc theo ngày Việt Nam)</p>
              <button className="btn outline" disabled={!data.items.length} onClick={exportCsv}>
                Xuất CSV trang này
              </button>
            </div>
            <div className="table-scroll">
              <table className="participants-table audit-table">
                <thead>
                  <tr>
                    <th>Thời gian</th>
                    <th>Người thực hiện</th>
                    <th>Thao tác</th>
                    <th>Chi tiết</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map(a => (
                    <tr key={a.id} className={a.action === 'Login.Failed' ? 'failed' : ''}>
                      <td>{formatTime(a.at)}</td>
                      <td>{a.actorName || <span className="muted">Không xác định</span>}</td>
                      <td>{AUDIT_LABELS[a.action] || a.action}</td>
                      <td className="wrap">{a.detail}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!data.items.length && <Empty>Không có dòng nhật ký khớp bộ lọc.</Empty>}
            </div>
            <Pager page={page} pages={Math.max(1, Math.ceil(data.total / data.pageSize))} onPage={setPage} />
          </>
        )}
      </LoadState>
    </>
  );
}
