import React, { useMemo, useRef, useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, useAction, useLoad } from '../shared.jsx';
import { courseInk, coursePattern } from '../ui/pattern.js';
import { Timeline } from './Timeline.jsx';
import { CategoryField } from './CategoryField.jsx';

export const courseFullName = course =>
  [course.code, course.title, course.semester].filter(Boolean).join(' - ');

const WEEKDAYS = ['Chủ Nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
function todayText() {
  const d = new Date();
  return `${WEEKDAYS[d.getDay()]}, ngày ${d.getDate()} tháng ${d.getMonth() + 1}`;
}

function givenName(fullName = '') {
  const words = String(fullName).trim().split(/\s+/);
  return words[words.length - 1] || fullName;
}

function usePrefs(userId) {
  const key = `lms-course-prefs-${userId}`;
  const [prefs, setPrefs] = useState(() => {
    try {
      return JSON.parse(localStorage.getItem(key) || '{}');
    } catch {
      return {};
    }
  });
  function toggle(kind, courseId) {
    setPrefs(previous => {
      const list = new Set(previous[kind] || []);
      if (list.has(courseId)) list.delete(courseId);
      else list.add(courseId);
      const next = { ...previous, [kind]: [...list] };
      try {
        localStorage.setItem(key, JSON.stringify(next));
      } catch {
        // Trình duyệt chặn lưu trữ: vẫn dùng được trong phiên hiện tại.
      }
      return next;
    });
  }
  return {
    starred: id => (prefs.starred || []).includes(id),
    hidden: id => (prefs.hidden || []).includes(id),
    toggle,
  };
}

function useStudentProgress(token, role) {
  return useLoad(
    signal =>
      role === 'Student'
        ? api('/api/students/me/dashboard', { token, signal }).then(data =>
            Object.fromEntries(
              (data.courseProgress || []).map(item => [
                item.courseId,
                item.publishedQuizCount ? item.quizCompletionPercent : null,
              ])
            )
          )
        : {},
    [token, role]
  );
}

function CourseImage({ course, prefs }) {
  return (
    <div
      className="cover"
      style={{
        '--drawing': coursePattern(course.code || course.id),
        '--ink': courseInk(course.code || course.id),
      }}
    >
      <span className="cover-code" aria-hidden="true">
        {course.code}
      </span>
      {prefs && (
        <button
          className={`star-toggle ${prefs.starred(course.id) ? 'on' : ''}`}
          aria-pressed={prefs.starred(course.id)}
          aria-label={prefs.starred(course.id) ? `Bỏ gắn sao ${course.title}` : `Gắn sao ${course.title}`}
          onClick={() => prefs.toggle('starred', course.id)}
        >
          {prefs.starred(course.id) ? '★' : '☆'}
        </button>
      )}
    </div>
  );
}

function CourseMenu({ course, prefs }) {
  const [open, setOpen] = useState(false);
  return (
    <div
      className="dropdown"
      onBlur={event => !event.currentTarget.contains(event.relatedTarget) && setOpen(false)}
    >
      <button
        className="icon-button"
        aria-label={`Thao tác với ${course.title}`}
        aria-expanded={open}
        onClick={() => setOpen(!open)}
      >
        ⋮
      </button>
      {open && (
        <div className="dropdown-menu right" role="menu">
          <button
            role="menuitem"
            onClick={() => {
              prefs.toggle('hidden', course.id);
              setOpen(false);
            }}
          >
            {prefs.hidden(course.id) ? 'Hiện lại trong danh sách' : 'Ẩn khỏi danh sách'}
          </button>
        </div>
      )}
    </div>
  );
}

function Progress({ value }) {
  if (value == null) return null;
  return (
    <div className="course-progress">
      <div className="bar" aria-hidden="true">
        <span style={{ width: `${value}%` }} />
      </div>
      <small>{value}% hoàn thành</small>
    </div>
  );
}

export function RecentCourses({ courses, onOpenCourse }) {
  const recent = courses
    .filter(course => course.lastAccessAt)
    .sort((a, b) => String(b.lastAccessAt).localeCompare(String(a.lastAccessAt)))
    .slice(0, 9);
  const track = useRef(null);
  const scroll = direction => track.current?.scrollBy({ left: direction * 320, behavior: 'smooth' });
  return (
    <section className="block">
      <div className="block-head">
        <h3>Vừa mở gần đây</h3>
        {recent.length > 2 && (
          <div className="btn-group">
            <button className="icon-button bordered" aria-label="Khóa học trước" onClick={() => scroll(-1)}>
              ‹
            </button>
            <button
              className="icon-button bordered"
              aria-label="Khóa học tiếp theo"
              onClick={() => scroll(1)}
            >
              ›
            </button>
          </div>
        )}
      </div>
      {recent.length ? (
        <div className="recent-track" ref={track}>
          {recent.map(course => (
            <article className="course-card small" key={course.id}>
              <CourseImage course={course} />
              <div className="course-card-body">
                <a
                  className="course-link"
                  href={`#/courses/${course.id}`}
                  onClick={event => {
                    event.preventDefault();
                    onOpenCourse(course.id);
                  }}
                >
                  {course.title}
                </a>
                <small className="muted">{course.category || 'Chưa phân nhóm chuyên môn'}</small>
              </div>
            </article>
          ))}
        </div>
      ) : (
        <p className="muted">Khóa học bạn mở sẽ hiện ở đây để quay lại nhanh.</p>
      )}
    </section>
  );
}

export function CourseOverview({ courses, token, role, userId, onOpenCourse }) {
  const prefs = usePrefs(userId);
  const progress = useStudentProgress(token, role);
  const [group, setGroup] = useState('all');
  const [semester, setSemester] = useState('');
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState('name');
  const [view, setView] = useState(() => {
    try {
      return localStorage.getItem('lms-course-view') || 'card';
    } catch {
      return 'card';
    }
  });
  const semesters = useMemo(
    () => [...new Set(courses.map(c => c.semester).filter(Boolean))].sort().reverse(),
    [courses]
  );
  const shown = courses
    .filter(course => (group === 'hidden' ? prefs.hidden(course.id) : !prefs.hidden(course.id)))
    .filter(course => group !== 'starred' || prefs.starred(course.id))
    .filter(course => !semester || course.semester === semester)
    .filter(course => {
      const q = search.trim().toLowerCase();
      return (
        !q ||
        courseFullName(course).toLowerCase().includes(q) ||
        (course.category || '').toLowerCase().includes(q)
      );
    })
    .sort((a, b) =>
      sort === 'access'
        ? String(b.lastAccessAt || '').localeCompare(String(a.lastAccessAt || ''))
        : courseFullName(a).localeCompare(courseFullName(b), 'vi')
    );
  function changeView(value) {
    setView(value);
    try {
      localStorage.setItem('lms-course-view', value);
    } catch {
      // bỏ qua
    }
  }
  const open = (event, id) => {
    event.preventDefault();
    onOpenCourse(id);
  };
  return (
    <section className="course-overview">
      <div className="overview-head">
        <h3>Tất cả khóa học</h3>
        <div className="segmented" role="group" aria-label="Lọc khóa học">
          {[
            ['all', 'Đang theo dõi'],
            ['starred', 'Gắn sao'],
            ['hidden', 'Đã ẩn'],
          ].map(([key, label]) => (
            <button
              key={key}
              className={group === key ? 'active' : ''}
              aria-pressed={group === key}
              onClick={() => setGroup(key)}
            >
              {label}
            </button>
          ))}
        </div>
      </div>
      <div className="overview-filters">
        <input
          type="search"
          placeholder="Tìm theo tên, mã hoặc nhóm chuyên môn"
          value={search}
          onChange={event => setSearch(event.target.value)}
          aria-label="Tìm khóa học"
        />
        <select value={semester} onChange={event => setSemester(event.target.value)} aria-label="Học kỳ">
          <option value="">Mọi học kỳ</option>
          {semesters.map(item => (
            <option key={item} value={item}>
              {item}
            </option>
          ))}
        </select>
        <select value={sort} onChange={event => setSort(event.target.value)} aria-label="Sắp xếp">
          <option value="name">Theo tên</option>
          <option value="access">Mở gần nhất</option>
        </select>
        <div className="segmented icons" role="group" aria-label="Kiểu hiển thị">
          {[
            ['card', 'Lưới', 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z'],
            ['list', 'Danh sách', 'M4 6h16M4 12h16M4 18h16'],
            ['summary', 'Kèm mô tả', 'M4 5h6v6H4zM13 6h7M13 10h5M4 15h16M4 19h11'],
          ].map(([key, label, d]) => (
            <button
              key={key}
              className={view === key ? 'active' : ''}
              aria-pressed={view === key}
              title={label}
              aria-label={label}
              onClick={() => changeView(key)}
            >
              <svg
                viewBox="0 0 24 24"
                width="18"
                height="18"
                fill="none"
                stroke="currentColor"
                strokeWidth="1.7"
                aria-hidden="true"
              >
                <path d={d} />
              </svg>
            </button>
          ))}
        </div>
      </div>
      {shown.length === 0 ? (
        <Empty>
          {courses.length === 0
            ? role === 'Lecturer'
              ? 'Bạn chưa có khóa học nào. Tạo khóa học ở mục Các khoá học của tôi.'
              : 'Bạn chưa tham gia khóa học nào. Nhập mã tham gia ở mục Các khoá học của tôi.'
            : 'Không có khóa học phù hợp bộ lọc.'}
        </Empty>
      ) : (
        <div className={`course-grid view-${view}`}>
          {shown.map(course => (
            <article className="course-card" key={course.id}>
              <CourseImage course={course} prefs={prefs} />
              <div className="course-card-body">
                <a
                  className="course-link"
                  href={`#/courses/${course.id}`}
                  onClick={event => open(event, course.id)}
                >
                  {course.title}
                </a>
                {course.isHidden && <span className="state-flag">Đang ẩn với sinh viên</span>}
                <small className="muted">
                  {[course.category || 'Chưa phân nhóm chuyên môn', course.semester]
                    .filter(Boolean)
                    .join(', ')}
                </small>
                {view === 'summary' && (
                  <p className="course-summary">
                    {course.description || 'Chưa có mô tả.'}
                    <br />
                    <small className="muted">
                      Giảng viên {course.lecturerName || 'chưa rõ'}, {course.enrollmentCount ?? 0} học viên
                    </small>
                  </p>
                )}
                {role === 'Student' && <Progress value={progress.data?.[course.id]} />}
                <div className="course-card-foot">
                  <CourseMenu course={course} prefs={prefs} />
                </div>
              </div>
            </article>
          ))}
        </div>
      )}
    </section>
  );
}

export function DashboardPage({ token, role, profile, onOpenCourse }) {
  const courses = useLoad(signal => api('/api/courses', { token, signal }), [token]);
  return (
    <div className="page">
      <header className="greeting">
        <h2>Xin chào, {givenName(profile.fullName)}</h2>
        <p>{todayText()}</p>
      </header>
      <LoadState resource={courses}>
        {courses.data && (
          <div className="dashboard-layout">
            <div>
              <RecentCourses courses={courses.data} onOpenCourse={onOpenCourse} />
              <CourseOverview
                courses={courses.data}
                token={token}
                role={role}
                userId={profile.userId}
                onOpenCourse={onOpenCourse}
              />
            </div>
            <aside className="block-column" aria-label="Khối bên">
              <Timeline token={token} onOpenCourse={onOpenCourse} compact />
            </aside>
          </div>
        )}
      </LoadState>
    </div>
  );
}

export function MyCoursesPage({ token, role, profile, onOpenCourse }) {
  const courses = useLoad(signal => api('/api/courses', { token, signal }), [token]);
  const [form, setForm] = useState(null);
  const [joinCode, setJoinCode] = useState('');
  const action = useAction();
  async function create(event) {
    event.preventDefault();
    await action.run(async () => {
      if (!form.code.trim() || !form.title.trim()) throw new Error('Nhập mã và tên khóa học.');
      const course = await api('/api/courses', { token, method: 'POST', body: form });
      setForm(null);
      onOpenCourse(course.id);
    }, 'Đã tạo khóa học.');
  }
  async function join(event) {
    event.preventDefault();
    await action.run(async () => {
      const enrollment = await api('/api/courses/enroll', {
        token,
        method: 'POST',
        body: { joinCode: joinCode.trim() },
      });
      setJoinCode('');
      onOpenCourse(enrollment.courseId);
    }, 'Đã tham gia khóa học.');
  }
  return (
    <div className="page">
      <div className="page-head">
        <h2 className="page-title">Khóa học</h2>
        {role === 'Lecturer' && !form && (
          <button
            className="btn primary"
            onClick={() =>
              setForm({ code: '', title: '', category: '', semester: 'HK1 2026-2027', description: '' })
            }
          >
            Tạo khóa học
          </button>
        )}
      </div>
      <Notice {...action} />
      {role === 'Lecturer' && form && (
        <form className="block form-block" onSubmit={create}>
          <h3>Khóa học mới</h3>
          <fieldset className="form-rows" disabled={action.busy}>
            <Field label="Mã khóa học (tên rút gọn)">
              <input
                required
                maxLength={40}
                placeholder="VD: 68CS1-CSDLNC"
                value={form.code}
                onChange={e => setForm({ ...form, code: e.target.value })}
              />
            </Field>
            <Field label="Tên khóa học">
              <input
                required
                maxLength={150}
                placeholder="VD: Cơ sở dữ liệu nâng cao"
                value={form.title}
                onChange={e => setForm({ ...form, title: e.target.value })}
              />
            </Field>
            <CategoryField
              token={token}
              value={form.category}
              onChange={category => setForm({ ...form, category })}
            />
            <Field label="Học kỳ">
              <input
                maxLength={40}
                placeholder="VD: HK1 2026-2027"
                value={form.semester}
                onChange={e => setForm({ ...form, semester: e.target.value })}
              />
            </Field>
            <Field label="Mô tả khóa học">
              <textarea
                rows={3}
                maxLength={2000}
                value={form.description}
                onChange={e => setForm({ ...form, description: e.target.value })}
              />
            </Field>
            <div className="form-actions">
              <button className="btn primary">Tạo và mở khóa học</button>
              <button type="button" className="btn secondary" onClick={() => setForm(null)}>
                Hủy
              </button>
            </div>
          </fieldset>
        </form>
      )}
      {role === 'Student' && (
        <form className="block join-block" onSubmit={join}>
          <fieldset className="inline" disabled={action.busy}>
            <Field label="Có mã tham gia từ giảng viên? Nhập vào đây để vào lớp">
              <input
                required
                maxLength={40}
                autoComplete="off"
                value={joinCode}
                onChange={e => setJoinCode(e.target.value.toUpperCase())}
              />
            </Field>
            <button className="btn primary">Vào lớp</button>
          </fieldset>
        </form>
      )}
      <LoadState resource={courses}>
        {courses.data && (
          <CourseOverview
            courses={courses.data}
            token={token}
            role={role}
            userId={profile.userId}
            onOpenCourse={onOpenCourse}
          />
        )}
      </LoadState>
    </div>
  );
}

export function SiteHome({ token, role, onOpenCourse }) {
  const courses = useLoad(signal => api('/api/courses', { token, signal }), [token]);
  const groups = useMemo(() => {
    const map = new Map();
    for (const course of courses.data || []) {
      const key = course.category || 'Chưa phân nhóm chuyên môn';
      if (!map.has(key)) map.set(key, []);
      map.get(key).push(course);
    }
    return [...map.entries()].sort(([a], [b]) => a.localeCompare(b, 'vi'));
  }, [courses.data]);
  const [closed, setClosed] = useState({});
  return (
    <div className="page">
      <section className="site-banner">
        <h2>Hệ thống quản lý học tập LMS-AI</h2>
        <p>Khóa học, học liệu, bài tập, đề kiểm tra và gợi ý ôn tập bằng AI trong cùng một nơi.</p>
      </section>
      <h3 className="section-title">
        {role === 'Admin' ? 'Danh mục khóa học' : 'Khóa học của bạn theo nhóm chuyên môn'}
      </h3>
      <LoadState resource={courses}>
        {courses.data &&
          (groups.length ? (
            groups.map(([category, list]) => (
              <section className="category-block" key={category}>
                <button
                  className="category-head"
                  aria-expanded={!closed[category]}
                  onClick={() => setClosed({ ...closed, [category]: !closed[category] })}
                >
                  <span className={`chevron ${closed[category] ? '' : 'open'}`} aria-hidden="true">
                    ›
                  </span>
                  {category} <small className="muted">({list.length})</small>
                </button>
                {!closed[category] && (
                  <div className="coursebox-list">
                    {list.map(course => (
                      <div className="coursebox" key={course.id}>
                        <div>
                          <a
                            href={`#/courses/${course.id}`}
                            onClick={event => {
                              event.preventDefault();
                              if (role !== 'Admin') onOpenCourse(course.id);
                            }}
                          >
                            {courseFullName(course)}
                          </a>
                          {course.description && <p className="muted">{course.description}</p>}
                        </div>
                        <small className="muted">
                          Giảng viên {course.lecturerName || 'chưa rõ'}, {course.enrollmentCount ?? 0} học
                          viên
                        </small>
                      </div>
                    ))}
                  </div>
                )}
              </section>
            ))
          ) : (
            <Empty>Chưa có khóa học.</Empty>
          ))}
      </LoadState>
    </div>
  );
}
