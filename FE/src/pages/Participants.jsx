import React, { useMemo, useState } from 'react';
import { api } from '../api.js';
import { LoadState, Notice, useAction, useLoad } from '../shared.jsx';
import { initials, sinceText, splitName, viInitial, VI_ALPHABET } from '../ui/pattern.js';
import { formatTime } from '../utils.js';
import { BulkEnroll } from './CourseTools.jsx';

const ROLE_LABEL = { Lecturer: 'Giảng viên', Student: 'Học viên' };
const PAGE_SIZE = 20;

function InitialBar({ label, value, onChange }) {
  return (
    <div className="initialbar" role="group" aria-label={label}>
      <span className="initialbar-label">{label}</span>
      <div className="pagination-bar">
        <button className={!value ? 'active' : ''} onClick={() => onChange('')}>
          Tất cả
        </button>
        {VI_ALPHABET.map(letter => (
          <button
            key={letter}
            className={value === letter ? 'active' : ''}
            onClick={() => onChange(letter)}
            aria-pressed={value === letter}
          >
            {letter}
          </button>
        ))}
      </div>
    </div>
  );
}

function matches(person, condition) {
  const { type, value } = condition;
  if (!value) return true;
  if (type === 'keyword') {
    const q = value.trim().toLowerCase();
    return [person.fullName, person.username, person.email].some(field =>
      (field || '').toLowerCase().includes(q)
    );
  }
  if (type === 'role') return person.role === value;
  if (type === 'status') return value === 'locked' ? person.isLocked === true : person.isLocked === false;
  if (type === 'access') {
    if (!person.lastAccessAt) return true;
    const days = Number(value);
    return (
      Date.now() -
        Date.parse(person.lastAccessAt.endsWith('Z') ? person.lastAccessAt : `${person.lastAccessAt}Z`) >
      days * 86400000
    );
  }
  return true;
}

export function Participants({ courseId, token, role, students = [], onChange }) {
  const list = useLoad(
    signal => api(`/api/courses/${courseId}/participants`, { token, signal }),
    [courseId, token]
  );
  const [filters, setFilters] = useState({ keyword: '', role: '', status: '', access: '' });
  const [given, setGiven] = useState('');
  const [family, setFamily] = useState('');
  const [sort, setSort] = useState({ key: 'family', dir: 1 });
  const [page, setPage] = useState(0);
  const [showAll, setShowAll] = useState(false);
  const [selected, setSelected] = useState(() => new Set());
  const [enrolling, setEnrolling] = useState(false);
  const action = useAction();
  const full = list.data?.fullDetails;
  const progress = useMemo(() => Object.fromEntries(students.map(s => [s.studentId, s])), [students]);

  const rows = useMemo(() => {
    if (!list.data) return [];
    const active = Object.entries(filters)
      .filter(([, value]) => value)
      .map(([type, value]) => ({ type, value }));
    return list.data.participants
      .map(person => ({ ...person, name: splitName(person.fullName) }))
      .filter(person => !given || viInitial(person.name.last) === given)
      .filter(person => !family || viInitial(person.name.family) === family)
      .filter(person => active.every(condition => matches(person, condition)))
      .sort((a, b) => {
        const key = p =>
          sort.key === 'family'
            ? `${p.name.family} ${p.name.given}`
            : sort.key === 'given'
              ? `${p.name.last} ${p.name.family}`
              : sort.key === 'role'
                ? p.role
                : String(p.lastAccessAt || '');
        return key(a).localeCompare(key(b), 'vi') * sort.dir;
      });
  }, [list.data, filters, given, family, sort]);

  const pages = Math.max(1, Math.ceil(rows.length / PAGE_SIZE));
  const current = Math.min(page, pages - 1);
  const visible = showAll ? rows : rows.slice(current * PAGE_SIZE, current * PAGE_SIZE + PAGE_SIZE);
  const toggleSort = key => setSort(previous => ({ key, dir: previous.key === key ? -previous.dir : 1 }));
  const arrow = key => (sort.key === key ? (sort.dir > 0 ? ' ▲' : ' ▼') : '');
  const selectable = visible.filter(person => person.role === 'Student');
  const allChecked = selectable.length > 0 && selectable.every(person => selected.has(person.userId));

  const setFilter = patch => {
    setFilters(previous => ({ ...previous, ...patch }));
    setPage(0);
  };
  function clear() {
    setFilters({ keyword: '', role: '', status: '', access: '' });
    setGiven('');
    setFamily('');
    setPage(0);
  }
  const filtering = Object.values(filters).some(Boolean) || given || family;
  async function unenrol(people) {
    if (!people.length) return;
    if (
      !window.confirm(
        `Gỡ ${people.length} học viên khỏi khóa học? Bài nộp cũ vẫn được giữ; học viên có thể ghi danh lại bằng mã tham gia.`
      )
    )
      return;
    await action.run(async () => {
      for (const person of people)
        await api(`/api/courses/${courseId}/students/${person.userId}`, { token, method: 'DELETE' });
      setSelected(new Set());
      list.reload();
      onChange?.();
    }, `Đã gỡ ${people.length} học viên khỏi khóa học.`);
  }
  function downloadCsv(people) {
    const escape = value => `"${String(value ?? '').replace(/"/g, '""')}"`;
    const lines = [
      ['Họ và tên', 'Tên đăng nhập', 'Email', 'Vai trò', 'Ghi danh', 'Truy cập gần nhất']
        .map(escape)
        .join(','),
      ...people.map(p =>
        [
          p.fullName,
          p.username,
          p.email,
          ROLE_LABEL[p.role],
          formatTime(p.enrolledAt),
          p.lastAccessAt ? formatTime(p.lastAccessAt) : 'Chưa bao giờ',
        ]
          .map(escape)
          .join(',')
      ),
    ];
    const blob = new Blob(['\ufeff' + lines.join('\r\n')], { type: 'text/csv;charset=utf-8' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `thanh-vien-khoa-${courseId}.csv`;
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }
  const chosen = rows.filter(person => selected.has(person.userId));

  return (
    <section className="participants">
      <div className="page-head">
        <h3 className="section-title">Thành viên</h3>
        {full && role === 'Lecturer' && (
          <button className="btn primary" onClick={() => setEnrolling(!enrolling)}>
            {enrolling ? 'Đóng' : 'Thêm học viên'}
          </button>
        )}
      </div>
      {enrolling && (
        <BulkEnroll
          courseId={courseId}
          token={token}
          onChange={() => {
            list.reload();
            onChange?.();
          }}
        />
      )}
      <Notice {...action} />
      <div className="people-toolbar">
        <input
          type="search"
          placeholder={full ? 'Tìm theo tên, tên đăng nhập hoặc email' : 'Tìm theo tên'}
          value={filters.keyword}
          onChange={event => setFilter({ keyword: event.target.value })}
          aria-label="Tìm thành viên"
        />
        <select
          value={filters.role}
          onChange={event => setFilter({ role: event.target.value })}
          aria-label="Vai trò"
        >
          <option value="">Mọi vai trò</option>
          <option value="Lecturer">Giảng viên</option>
          <option value="Student">Học viên</option>
        </select>
        {full && (
          <>
            <select
              value={filters.status}
              onChange={event => setFilter({ status: event.target.value })}
              aria-label="Trạng thái tài khoản"
            >
              <option value="">Mọi trạng thái</option>
              <option value="active">Đang hoạt động</option>
              <option value="locked">Bị khóa</option>
            </select>
            <select
              value={filters.access}
              onChange={event => setFilter({ access: event.target.value })}
              aria-label="Lần vào khóa học"
            >
              <option value="">Mọi lần vào lớp</option>
              <option value="7">Không vào lớp hơn 7 ngày</option>
              <option value="14">Không vào lớp hơn 14 ngày</option>
              <option value="30">Không vào lớp hơn 30 ngày</option>
            </select>
          </>
        )}
        {filtering && (
          <button className="link-button" onClick={clear}>
            Bỏ lọc
          </button>
        )}
      </div>
      <LoadState resource={list}>
        {list.data && (
          <>
            <div className="letters">
              <InitialBar
                label="Chữ đầu của tên"
                value={given}
                onChange={value => {
                  setGiven(value);
                  setPage(0);
                }}
              />
              <InitialBar
                label="Chữ đầu của họ"
                value={family}
                onChange={value => {
                  setFamily(value);
                  setPage(0);
                }}
              />
            </div>
            <p className="found">{rows.length} người trong danh sách</p>
            {!showAll && pages > 1 && <Pager pages={pages} current={current} onPage={setPage} />}
            <div className="table-scroll">
              <table className="participants-table">
                <thead>
                  <tr>
                    {full && (
                      <th className="check">
                        <input
                          type="checkbox"
                          aria-label="Chọn tất cả học viên trên trang"
                          checked={allChecked}
                          onChange={event => {
                            const next = new Set(selected);
                            selectable.forEach(person =>
                              event.target.checked ? next.add(person.userId) : next.delete(person.userId)
                            );
                            setSelected(next);
                          }}
                        />
                      </th>
                    )}
                    <th>
                      <button className="sort" onClick={() => toggleSort('family')}>
                        Họ tên{arrow('family')}
                      </button>
                      <button
                        className="sort minor"
                        onClick={() => toggleSort('given')}
                        title="Sắp xếp theo tên"
                      >
                        theo tên{arrow('given')}
                      </button>
                    </th>
                    {full && <th>Tên đăng nhập</th>}
                    {full && <th>Email</th>}
                    <th>
                      <button className="sort" onClick={() => toggleSort('role')}>
                        Vai trò{arrow('role')}
                      </button>
                    </th>
                    {full && (
                      <th>
                        <button className="sort" onClick={() => toggleSort('access')}>
                          Vào lớp gần nhất{arrow('access')}
                        </button>
                      </th>
                    )}
                    {full && <th>Đề đã làm</th>}
                    {full && <th>Trạng thái</th>}
                  </tr>
                </thead>
                <tbody>
                  {visible.map(person => {
                    const stats = progress[person.userId];
                    return (
                      <tr key={person.userId} className={person.isMe ? 'me' : ''}>
                        {full && (
                          <td className="check">
                            {person.role === 'Student' && (
                              <input
                                type="checkbox"
                                aria-label={`Chọn ${person.fullName}`}
                                checked={selected.has(person.userId)}
                                onChange={event => {
                                  const next = new Set(selected);
                                  if (event.target.checked) next.add(person.userId);
                                  else next.delete(person.userId);
                                  setSelected(next);
                                }}
                              />
                            )}
                          </td>
                        )}
                        <td>
                          <span className="person">
                            <span className="avatar" aria-hidden="true">
                              {initials(person.fullName)}
                            </span>
                            <b>{person.fullName}</b>
                            {person.isMe && <small className="muted"> (bạn)</small>}
                          </span>
                        </td>
                        {full && <td>{person.username}</td>}
                        {full && <td>{person.email || <span className="muted">—</span>}</td>}
                        <td>{ROLE_LABEL[person.role] || person.role}</td>
                        {full && (
                          <td title={person.lastAccessAt ? formatTime(person.lastAccessAt) : ''}>
                            {sinceText(person.lastAccessAt)}
                          </td>
                        )}
                        {full && (
                          <td>
                            {person.role === 'Student' && stats
                              ? stats.publishedQuizCount
                                ? `${stats.completedQuizCount}/${stats.publishedQuizCount} (${stats.quizCompletionPercent}%)`
                                : 'Chưa có đề'
                              : ''}
                          </td>
                        )}
                        {full && (
                          <td>
                            <span className={`status-pill ${person.isLocked ? 'locked' : 'active'}`}>
                              {person.isLocked ? 'Bị khóa' : 'Hoạt động'}
                            </span>
                            {person.role === 'Student' && (
                              <button
                                className="icon-button"
                                title="Gỡ khỏi khóa học"
                                aria-label={`Gỡ ${person.fullName} khỏi khóa học`}
                                onClick={() => unenrol([person])}
                              >
                                <svg
                                  viewBox="0 0 24 24"
                                  width="17"
                                  height="17"
                                  fill="none"
                                  stroke="currentColor"
                                  strokeWidth="1.7"
                                  strokeLinecap="round"
                                  strokeLinejoin="round"
                                  aria-hidden="true"
                                >
                                  <path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3" />
                                </svg>
                              </button>
                            )}
                          </td>
                        )}
                      </tr>
                    );
                  })}
                  {!visible.length && (
                    <tr>
                      <td colSpan={9} className="muted">
                        Không có người tham gia phù hợp.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
            {!showAll && pages > 1 && <Pager pages={pages} current={current} onPage={setPage} />}
            {rows.length > PAGE_SIZE && (
              <button className="link-button" onClick={() => setShowAll(!showAll)}>
                {showAll ? `Hiện ${PAGE_SIZE} mỗi trang` : `Hiện tất cả ${rows.length}`}
              </button>
            )}
            {full && (
              <div className="bulk-actions">
                <label>
                  Với những người đã chọn{' '}
                  <select
                    value=""
                    disabled={!chosen.length || action.busy}
                    onChange={event => {
                      if (event.target.value === 'remove') unenrol(chosen);
                      if (event.target.value === 'csv') downloadCsv(chosen);
                    }}
                  >
                    <option value="">Chọn…</option>
                    <option value="csv">Tải danh sách (CSV)</option>
                    <option value="remove">Gỡ khỏi khóa học</option>
                  </select>
                </label>
                <small className="muted">Đã chọn {chosen.length}</small>
              </div>
            )}
          </>
        )}
      </LoadState>
    </section>
  );
}

function Pager({ pages, current, onPage }) {
  return (
    <nav className="pager" aria-label="Phân trang">
      {current > 0 && (
        <button onClick={() => onPage(current - 1)} aria-label="Trang trước">
          «
        </button>
      )}
      {Array.from({ length: pages }, (_, index) => (
        <button
          key={index}
          className={index === current ? 'active' : ''}
          aria-current={index === current ? 'page' : undefined}
          onClick={() => onPage(index)}
        >
          {index + 1}
        </button>
      ))}
      {current < pages - 1 && (
        <button onClick={() => onPage(current + 1)} aria-label="Trang sau">
          »
        </button>
      )}
    </nav>
  );
}
