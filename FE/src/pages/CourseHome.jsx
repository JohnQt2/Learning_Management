import React, { useEffect, useMemo, useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, useAction, useLoad } from '../shared.jsx';
import {
  apiTimestamp,
  formatFileSize,
  formatTime,
  fromLocalInput,
  moodleDate,
  SUBMISSION_STATUS,
  toLocalInput,
  validateUpload,
} from '../utils.js';
import { courseInk, coursePattern } from '../ui/pattern.js';
import { Participants } from './Participants.jsx';
import { CategoryField } from './CategoryField.jsx';
import { CourseAnnouncements } from './Announcements.jsx';
import { CourseForum } from './Forum.jsx';
import { Gradebook } from './Gradebook.jsx';
import { QuestionBank } from './Questions.jsx';
import { LecturerQuizzes, settingsSummary, StudentQuizzes } from './Quizzes.jsx';
import { CourseResults } from './Results.jsx';
import { CourseStatistics } from './Dashboard.jsx';
import { AiGeneration, MaterialList } from './Materials.jsx';
import { AiSettings, CopyCourse, MaterialSummaries } from './CourseTools.jsx';
import {
  AssignmentForm,
  deadlineText,
  GradingTable,
  LecturerAssignments,
  StudentAssignments,
  SubmitBox,
} from './Assignments.jsx';

// ---------- Biểu tượng hoạt động theo màu của Moodle 4 (giao tiếp: cam, đánh giá: hồng, nội dung: xanh)
const ACTIVITY = {
  announcements: { label: 'Diễn đàn', purpose: 'communication', glyph: 'forum' },
  forum: { label: 'Diễn đàn', purpose: 'communication', glyph: 'forum' },
  assignment: { label: 'Bài tập', purpose: 'assessment', glyph: 'assign' },
  quiz: { label: 'Đề kiểm tra', purpose: 'assessment', glyph: 'quiz' },
  file: { label: 'Tệp', purpose: 'content', glyph: 'file' },
  url: { label: 'URL', purpose: 'content', glyph: 'url' },
};

function Glyph({ name }) {
  const common = {
    width: 22,
    height: 22,
    viewBox: '0 0 24 24',
    fill: 'none',
    stroke: 'currentColor',
    strokeWidth: 1.8,
    strokeLinecap: 'round',
    strokeLinejoin: 'round',
    'aria-hidden': true,
  };
  if (name === 'forum')
    return (
      <svg {...common}>
        <path d="M4 5h16v10H9l-5 4z" />
        <path d="M8 9h8M8 12h5" />
      </svg>
    );
  if (name === 'assign')
    return (
      <svg {...common}>
        <path d="M6 3h9l3 3v15H6z" />
        <path d="M9 13l2 2 4-4" />
      </svg>
    );
  if (name === 'quiz')
    return (
      <svg {...common}>
        <path d="M5 4h14v16H5z" />
        <path d="M8 9l1.5 1.5L12 8M8 15l1.5 1.5L12 14M14 9h3M14 15h3" />
      </svg>
    );
  if (name === 'url')
    return (
      <svg {...common}>
        <circle cx="12" cy="12" r="8" />
        <path d="M4 12h16M12 4c2.5 2.5 2.5 13.5 0 16M12 4c-2.5 2.5-2.5 13.5 0 16" />
      </svg>
    );
  return (
    <svg {...common}>
      <path d="M6 3h8l4 4v14H6z" />
      <path d="M14 3v4h4" />
    </svg>
  );
}

export function ActivityIcon({ type, small = false }) {
  const meta = ACTIVITY[type] || ACTIVITY.file;
  return (
    <span className={`activity-icon ${meta.purpose} ${small ? 'mini' : ''}`}>
      <Glyph name={meta.glyph} />
    </span>
  );
}

// ---------- Tiện ích
const encodeActivity = (type, id) => (id == null || id === '' ? type : `${type}-${id}`);
export function decodeActivity(value = '') {
  const match = /^([a-z]+(?:-[a-z]+)?)(?:-(\d+))?$/.exec(value);
  if (!match) return null;
  return { type: match[1], id: match[2] ? Number(match[2]) : null };
}

function restrictionLines(topic, quizzes) {
  const lines = [];
  if (topic.availableFrom) lines.push(`Từ ${moodleDate(topic.availableFrom)}`);
  if (topic.availableUntil) lines.push(`Trước ${moodleDate(topic.availableUntil)}`);
  if (topic.requiredQuizId) {
    const quiz = quizzes.find(item => item.id === topic.requiredQuizId);
    lines.push(
      `Bạn đạt điểm từ ${topic.requiredScore ?? 0} trở lên trong đề kiểm tra "${quiz?.title || `#${topic.requiredQuizId}`}"`
    );
  }
  return lines;
}

function hostOf(url) {
  try {
    return new URL(url).hostname.replace(/^www\./, '');
  } catch {
    return url;
  }
}

function remaining(value) {
  const diff = apiTimestamp(value) - Date.now();
  if (!Number.isFinite(diff)) return '';
  const abs = Math.abs(diff);
  const days = Math.floor(abs / 86400000);
  const hours = Math.floor((abs % 86400000) / 3600000);
  const text = days
    ? `${days} ngày ${hours} giờ`
    : `${hours} giờ ${Math.floor((abs % 3600000) / 60000)} phút`;
  return diff >= 0 ? `Còn ${text}` : `Đã quá hạn ${text}`;
}

function useStored(key, initial) {
  const [value, setValue] = useState(() => {
    try {
      const saved = localStorage.getItem(key);
      return saved == null ? initial : JSON.parse(saved);
    } catch {
      return initial;
    }
  });
  function update(next) {
    setValue(next);
    try {
      localStorage.setItem(key, JSON.stringify(next));
    } catch {
      // Không lưu được thì vẫn dùng trong phiên.
    }
  }
  return [value, update];
}

// Gom các hoạt động của khóa học theo chủ đề; topicId null = mục "Chung".
function buildSections(data) {
  const byTopic = new Map();
  const push = (topicId, item) => {
    const key = topicId ?? 0;
    if (!byTopic.has(key)) byTopic.set(key, []);
    byTopic.get(key).push(item);
  };
  for (const m of data.materials)
    push(m.topicId, { type: 'file', id: m.id, name: m.title || m.originalFileName, item: m });
  for (const r of data.resources) push(r.topicId, { type: 'url', id: r.id, name: r.title, item: r });
  for (const a of data.assignments) push(a.topicId, { type: 'assignment', id: a.id, name: a.title, item: a });
  for (const q of data.quizzes) push(q.topicId, { type: 'quiz', id: q.id, name: q.title, item: q });
  return byTopic;
}

// ---------- Trang khóa học
export function CourseHome({ token, role, courseId, route, onRoute }) {
  const course = useLoad(signal => api(`/api/courses/${courseId}`, { token, signal }), [courseId, token]);
  const data = useLoad(
    async signal => {
      const get = path => api(`/api/courses/${courseId}/${path}`, { token, signal });
      const [topics, materials, quizzes, resources, assignments] = await Promise.all([
        get('topics'),
        get('materials'),
        get('quizzes'),
        get('resources'),
        get('assignments'),
      ]);
      const result = {
        topics,
        materials,
        quizzes,
        resources,
        assignments,
        questions: [],
        students: [],
        attempts: [],
        myAttempts: [],
      };
      if (role === 'Lecturer') {
        const [questions, students, attempts] = await Promise.all([
          get('questions'),
          get('students'),
          get('attempts'),
        ]);
        Object.assign(result, { questions, students, attempts });
      } else if (role === 'Student') {
        result.myAttempts = await api('/api/students/me/attempts', { token, signal });
      }
      return result;
    },
    [courseId, token, role]
  );
  useEffect(() => {
    // Ghi lần truy cập (cho "khóa học truy cập gần đây" và cột "Lần truy cập gần nhất"); lỗi không ảnh hưởng trang.
    if (role !== 'Admin') api(`/api/courses/${courseId}/access`, { token, method: 'POST' }).catch(() => {});
  }, [courseId, token, role]);
  const [editMode, setEditMode] = useStored('lms-edit-mode', false);
  const tab = route.tab || 'content';
  const activity = tab === 'activity' ? decodeActivity(route.activity) : null;
  const go = (nextTab, nextActivity = '') => {
    onRoute(nextTab, nextActivity);
    window.scrollTo({ top: 0 });
  };
  const openActivity = (type, id) => go('activity', encodeActivity(type, id));
  const lecturer = role === 'Lecturer';
  const admin = role === 'Admin';
  const tabs = [
    ['content', 'Nội dung'],
    ['participants', 'Thành viên'],
    ...(admin ? [] : [['grades', 'Điểm']]),
    ...(lecturer
      ? [
          ['questions', 'Ngân hàng câu hỏi'],
          ['statistics', 'Báo cáo'],
          ['settings', 'Cài đặt'],
        ]
      : []),
  ];
  const more = [
    ['announcements', 'Thông báo'],
    ['forum', 'Diễn đàn thảo luận'],
    ...(admin
      ? []
      : [
          ['assignments', 'Tất cả bài tập'],
          ['quizzes', 'Tất cả đề kiểm tra'],
        ]),
  ];
  const [moreOpen, setMoreOpen] = useState(false);
  return (
    <LoadState resource={course}>
      {course.data && (
        <div className="course-page">
          <CourseCover course={course.data} />
          <div className="course-main">
            {admin && (
              <p className="admin-viewing" role="note">
                Bạn đang xem khóa học với quyền quản trị: chỉ xem nội dung và thành viên. Đổi giảng viên,
                ẩn/hiện, ghi danh hoặc xóa khóa học ở trang <a href="#/admin/courses">Quản trị › Khóa học</a>.
              </p>
            )}
            {!admin && course.data.isHidden && (
              <p className="admin-viewing" role="note">
                Khóa học đang tạm ẩn: sinh viên không thấy và không vào được cho đến khi quản trị viên hiện
                lại.
              </p>
            )}
            <nav className="secondary-nav" aria-label="Điều hướng khóa học">
              {tabs.map(([key, label]) => (
                <button
                  key={key}
                  className={tab === key ? 'active' : ''}
                  aria-current={tab === key ? 'page' : undefined}
                  onClick={() => go(key)}
                >
                  {label}
                </button>
              ))}
              <div
                className="dropdown"
                onBlur={event => !event.currentTarget.contains(event.relatedTarget) && setMoreOpen(false)}
              >
                <button
                  className={more.some(([key]) => key === tab) ? 'active' : ''}
                  aria-expanded={moreOpen}
                  onClick={() => setMoreOpen(!moreOpen)}
                >
                  Khác ▾
                </button>
                {moreOpen && (
                  <div className="dropdown-menu" role="menu">
                    {more.map(([key, label]) => (
                      <button
                        key={key}
                        role="menuitem"
                        onClick={() => {
                          setMoreOpen(false);
                          go(key);
                        }}
                      >
                        {label}
                      </button>
                    ))}
                  </div>
                )}
              </div>
              {lecturer && (
                <label className="edit-switch">
                  <input
                    type="checkbox"
                    role="switch"
                    checked={editMode}
                    onChange={event => setEditMode(event.target.checked)}
                  />
                  <span>Soạn nội dung</span>
                </label>
              )}
            </nav>
            <LoadState resource={data}>
              {data.data && (
                <div className="course-body">
                  {tab === 'content' && (
                    <CourseContent
                      course={course.data}
                      data={data.data}
                      token={token}
                      role={role}
                      editMode={lecturer && editMode}
                      onOpen={openActivity}
                      onChange={data.reload}
                      lecturer={lecturer}
                    />
                  )}
                  {tab === 'activity' && activity && (
                    <ActivityView
                      key={route.activity}
                      activity={activity}
                      course={course.data}
                      data={data.data}
                      token={token}
                      role={role}
                      onBack={() => go('content')}
                      onOpen={openActivity}
                      onChange={data.reload}
                    />
                  )}
                  {tab === 'participants' && (
                    <Participants
                      courseId={courseId}
                      token={token}
                      role={role}
                      students={data.data.students}
                      onChange={data.reload}
                    />
                  )}
                  {tab === 'grades' && !admin && <Gradebook courseId={courseId} token={token} role={role} />}
                  {tab === 'questions' && lecturer && (
                    <QuestionBank
                      courseId={courseId}
                      token={token}
                      topics={data.data.topics}
                      materials={data.data.materials}
                      questions={data.data.questions}
                      onChange={data.reload}
                    />
                  )}
                  {tab === 'statistics' && lecturer && (
                    <>
                      <CourseStatistics courseId={courseId} token={token} />
                      <CourseResults token={token} attempts={data.data.attempts} />
                    </>
                  )}
                  {tab === 'settings' && lecturer && (
                    <CourseSettings course={course.data} token={token} onSaved={course.reload} />
                  )}
                  {tab === 'announcements' && (
                    <CourseAnnouncements courseId={courseId} token={token} role={role} />
                  )}
                  {tab === 'forum' && <CourseForum courseId={courseId} token={token} role={role} />}
                  {tab === 'assignments' &&
                    !admin &&
                    (lecturer ? (
                      <LecturerAssignments courseId={courseId} token={token} topics={data.data.topics} />
                    ) : (
                      <StudentAssignments courseId={courseId} token={token} />
                    ))}
                  {tab === 'quizzes' &&
                    !admin &&
                    (lecturer ? (
                      <LecturerQuizzes
                        courseId={courseId}
                        token={token}
                        quizzes={data.data.quizzes}
                        questions={data.data.questions}
                        topics={data.data.topics}
                        onChange={data.reload}
                      />
                    ) : (
                      <StudentQuizzes token={token} quizzes={data.data.quizzes} />
                    ))}
                </div>
              )}
            </LoadState>
          </div>
        </div>
      )}
    </LoadState>
  );
}

// ---------- Bìa khóa học: giấy kẻ ô kiểu bản vẽ, mã khóa học như khung tên bản vẽ
function CourseCover({ course }) {
  const key = course.code || course.id;
  return (
    <header className="course-cover" style={{ '--ink': courseInk(key), '--drawing': coursePattern(key) }}>
      <div className="course-cover-inner">
        <p className="cover-code">{course.code}</p>
        <h2>{course.title}</h2>
        <dl className="cover-meta">
          {course.category && (
            <div>
              <dt>Nhóm chuyên môn</dt>
              <dd>{course.category}</dd>
            </div>
          )}
          {course.semester && (
            <div>
              <dt>Học kỳ</dt>
              <dd>{course.semester}</dd>
            </div>
          )}
          {course.lecturerName && (
            <div>
              <dt>Giảng viên</dt>
              <dd>{course.lecturerName}</dd>
            </div>
          )}
          <div>
            <dt>Học viên</dt>
            <dd>{course.enrollmentCount ?? 0}</dd>
          </div>
        </dl>
      </div>
    </header>
  );
}

// ---------- Mục lục bên phải trang nội dung
function CourseOutline({ data, lecturer, sections, onSection }) {
  const groups = [
    { id: 0, number: '', name: 'Chung', count: 2 + (sections.get(0) || []).length },
    ...data.topics.map((topic, index) => ({
      id: topic.id,
      number: index + 1,
      name: topic.name,
      topic,
      count: topic.locked ? 0 : (sections.get(topic.id) || []).length,
    })),
  ];
  return (
    <nav className="outline-nav" aria-label="Mục lục khóa học">
      <p className="outline-title">Mục lục</p>
      <ol>
        {groups.map(group => (
          <li key={group.id}>
            <button onClick={() => onSection(group.id)}>
              <span className="outline-number">{group.number}</span>
              <span className="outline-name">
                {group.name}
                {group.topic?.locked && <span className="outline-flag">khóa</span>}
                {lecturer && group.topic?.isHidden && <span className="outline-flag">ẩn</span>}
              </span>
              <span className="outline-count">{group.count}</span>
            </button>
          </li>
        ))}
      </ol>
    </nav>
  );
}

// ---------- Nội dung khóa học theo chủ đề
function CourseContent({ course, data, token, role, editMode, onOpen, onChange, lecturer }) {
  const sections = useMemo(() => buildSections(data), [data]);
  const [collapsed, setCollapsed] = useState({});
  const [editingTopic, setEditingTopic] = useState(null);
  const [chooser, setChooser] = useState(null);
  const action = useAction();
  const allIds = [0, ...data.topics.map(topic => topic.id)];
  const allCollapsed = allIds.every(id => collapsed[id]);
  const done = useMemo(() => {
    const attempted = new Set(data.myAttempts.map(attempt => attempt.quizId));
    return { attempted };
  }, [data.myAttempts]);
  async function addTopic() {
    await action.run(async () => {
      const topic = await api(`/api/courses/${course.id}/topics`, {
        token,
        method: 'POST',
        body: { name: `Chủ đề ${data.topics.length + 1}` },
      });
      onChange();
      setEditingTopic(topic.id);
    }, 'Đã thêm chủ đề mới. Đặt tên và tóm tắt cho chủ đề.');
  }
  async function move(topic, direction) {
    const ids = data.topics.map(item => item.id);
    const index = ids.indexOf(topic.id);
    const target = index + direction;
    if (target < 0 || target >= ids.length) return;
    [ids[index], ids[target]] = [ids[target], ids[index]];
    await action.run(async () => {
      await api(`/api/courses/${course.id}/topics/order`, { token, method: 'PUT', body: { topicIds: ids } });
      onChange();
    });
  }
  async function toggleHidden(topic) {
    await action.run(
      async () => {
        await api(`/api/courses/${course.id}/topics/${topic.id}/settings`, {
          token,
          method: 'PUT',
          body: {
            summary: topic.summary,
            isHidden: !topic.isHidden,
            availableFrom: topic.availableFrom,
            availableUntil: topic.availableUntil,
            requiredQuizId: topic.requiredQuizId,
            requiredScore: topic.requiredScore,
          },
        });
        onChange();
      },
      topic.isHidden ? 'Đã hiện chủ đề với sinh viên.' : 'Đã ẩn chủ đề với sinh viên.'
    );
  }
  async function removeTopic(topic) {
    if (
      !window.confirm(`Xóa chủ đề "${topic.name}"? Chỉ xóa được chủ đề không còn hoạt động hay câu hỏi nào.`)
    )
      return;
    await action.run(async () => {
      await api(`/api/courses/${course.id}/topics/${topic.id}`, { token, method: 'DELETE' });
      onChange();
    }, 'Đã xóa chủ đề.');
  }
  async function removeActivity(entry) {
    if (!window.confirm(`Xóa "${entry.name}"?`)) return;
    const path = {
      file: `/api/materials/${entry.id}`,
      url: `/api/resources/${entry.id}`,
      assignment: `/api/assignments/${entry.id}`,
    }[entry.type];
    await action.run(async () => {
      await api(path, { token, method: 'DELETE' });
      onChange();
    }, 'Đã xóa hoạt động.');
  }
  const status = entry => {
    if (role !== 'Student') return null;
    if (entry.type === 'assignment') {
      const mine = entry.item.mySubmission;
      if (mine?.grade != null) return { ok: true, text: `Điểm ${mine.grade}/${entry.item.maxGrade}` };
      if (mine) return { ok: true, text: 'Đã nộp' };
      if (apiTimestamp(entry.item.dueAt) < Date.now()) return { ok: false, text: 'Quá hạn' };
      return { text: 'Chưa nộp' };
    }
    if (entry.type === 'quiz')
      return done.attempted.has(entry.id) ? { ok: true, text: 'Đã làm' } : { text: 'Chưa làm' };
    return null;
  };
  const renderSection = (id, name, summary, items, topic, number = '') => {
    const isCollapsed = collapsed[id];
    const restrictions = topic ? restrictionLines(topic, data.quizzes) : [];
    const chooseTypes = topic ? ['assignment', 'quiz', 'file', 'url'] : ['assignment', 'quiz'];
    return (
      <section
        className={`course-section ${topic?.isHidden ? 'is-hidden' : ''}`}
        id={`section-${id}`}
        key={id}
      >
        <div className="section-head">
          <button
            className={`chevron big ${isCollapsed ? '' : 'open'}`}
            aria-expanded={!isCollapsed}
            aria-label={isCollapsed ? `Mở ${name}` : `Thu gọn ${name}`}
            onClick={() => setCollapsed({ ...collapsed, [id]: !isCollapsed })}
          >
            ›
          </button>
          {number !== '' && <span className="section-number">{number}</span>}
          <h3>{name}</h3>
          {topic?.isHidden && <span className="badge">Sinh viên chưa thấy</span>}
          {editMode && topic && (
            <SectionMenu
              topic={topic}
              first={data.topics[0]?.id === topic.id}
              last={data.topics[data.topics.length - 1]?.id === topic.id}
              busy={action.busy}
              onEdit={() => setEditingTopic(topic.id)}
              onMove={direction => move(topic, direction)}
              onToggle={() => toggleHidden(topic)}
              onDelete={() => removeTopic(topic)}
            />
          )}
        </div>
        {!isCollapsed && (
          <div className="section-body">
            {editingTopic === topic?.id && topic ? (
              <SectionEditor
                course={course}
                topic={topic}
                quizzes={data.quizzes}
                token={token}
                onDone={saved => {
                  setEditingTopic(null);
                  if (saved) onChange();
                }}
              />
            ) : (
              <>
                {summary && <p className="section-summary pre-line">{summary}</p>}
                {topic?.locked ? (
                  <div className="restriction">
                    <span className="restriction-label">Đang khóa.</span> {topic.lockReason}
                  </div>
                ) : (
                  restrictions.length > 0 && (
                    <div className="restriction">
                      <span className="restriction-label">Sinh viên chỉ mở được khi:</span>
                      <ul>
                        {restrictions.map(line => (
                          <li key={line}>{line}</li>
                        ))}
                      </ul>
                    </div>
                  )
                )}
                {items.length > 0 && (
                  <ul className="activity-list">
                    {items.map(entry => (
                      <ActivityRow
                        key={`${entry.type}-${entry.id}`}
                        entry={entry}
                        role={role}
                        status={status(entry)}
                        editMode={editMode}
                        onOpen={() => onOpen(entry.type, entry.id)}
                        onDelete={
                          ['file', 'url', 'assignment'].includes(entry.type)
                            ? () => removeActivity(entry)
                            : null
                        }
                      />
                    ))}
                  </ul>
                )}
                {!items.length && !topic?.locked && topic && !editMode && (
                  <p className="muted small">Chưa có hoạt động.</p>
                )}
                {editMode && (
                  <button
                    className="add-activity"
                    onClick={() => setChooser({ topicId: topic?.id || 0, types: chooseTypes })}
                  >
                    + Thêm nội dung vào chủ đề này
                  </button>
                )}
              </>
            )}
          </div>
        )}
      </section>
    );
  };
  const general = [
    { type: 'announcements', id: null, name: 'Thông báo', item: {} },
    { type: 'forum', id: null, name: 'Diễn đàn thảo luận', item: {} },
    ...(sections.get(0) || []),
  ];
  const jump = id => {
    setCollapsed(previous => ({ ...previous, [id]: false }));
    setTimeout(
      () => document.getElementById(`section-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'start' }),
      30
    );
  };
  return (
    <div className="content-layout">
      <div className="course-content">
        <Notice {...action} />
        <div className="content-tools">
          <button
            className="link-button"
            onClick={() => setCollapsed(allCollapsed ? {} : Object.fromEntries(allIds.map(id => [id, true])))}
          >
            {allCollapsed ? 'Mở tất cả chủ đề' : 'Thu gọn tất cả'}
          </button>
        </div>
        {renderSection(0, 'Chung', course.description, general, null)}
        {data.topics.map((topic, index) =>
          renderSection(
            topic.id,
            topic.name,
            topic.summary,
            topic.locked ? [] : sections.get(topic.id) || [],
            topic,
            index + 1
          )
        )}
        {editMode && (
          <button className="add-section" disabled={action.busy} onClick={addTopic}>
            + Thêm chủ đề mới
          </button>
        )}
        {!data.topics.length && !editMode && role === 'Lecturer' && (
          <p className="muted">
            Bật "Soạn nội dung" ở thanh tab để thêm chủ đề, bài tập, đề kiểm tra và tài liệu.
          </p>
        )}
        {chooser && (
          <ActivityChooser
            types={chooser.types}
            onClose={() => setChooser(null)}
            onPick={type => {
              const topicId = chooser.topicId;
              setChooser(null);
              onOpen(`new-${type}`, topicId);
            }}
          />
        )}
      </div>
      <CourseOutline data={data} lecturer={lecturer} sections={sections} onSection={jump} />
    </div>
  );
}

function ActivityRow({ entry, role, status, editMode, onOpen, onDelete }) {
  const { type, item } = entry;
  const meta = ACTIVITY[type];
  const details = [];
  if (type === 'assignment') {
    if (item.allowFrom) details.push(['Mở', moodleDate(item.allowFrom)]);
    details.push(['Hạn chót', moodleDate(item.dueAt)]);
  }
  if (type === 'quiz') {
    if (item.settings?.openAt) details.push(['Mở', moodleDate(item.settings.openAt)]);
    if (item.settings?.closeAt) details.push(['Đóng', moodleDate(item.settings.closeAt)]);
    if (item.settings?.timeLimitMinutes)
      details.push(['Thời gian làm bài', `${item.settings.timeLimitMinutes} phút`]);
  }
  const extra =
    type === 'file'
      ? [
          (item.fileFormat || '').replace(/^\./, '').toUpperCase(),
          item.sizeBytes ? formatFileSize(item.sizeBytes) : '',
        ]
          .filter(Boolean)
          .join(', ')
      : type === 'url'
        ? hostOf(item.url)
        : '';
  return (
    <li className="activity-item">
      <ActivityIcon type={type} />
      <div className="activity-info">
        <small className="activity-type">{meta.label}</small>
        <button className="activity-name" onClick={onOpen}>
          {entry.name}
        </button>
        {extra && <small className="muted"> {extra}</small>}
        {type === 'quiz' && role === 'Lecturer' && item.status === 'Draft' && (
          <span className="badge amber">Bản nháp – sinh viên chưa thấy</span>
        )}
        {type === 'quiz' && item.status === 'Closed' && <span className="badge">Đã đóng</span>}
        {details.length > 0 && (
          <div className="activity-dates">
            {details.map(([label, value]) => (
              <span key={label}>
                <b>{label}:</b> {value}
              </span>
            ))}
          </div>
        )}
        {type === 'assignment' && role === 'Lecturer' && (
          <small className="muted">
            Đã nộp {item.submittedCount}/{item.studentCount}, cần chấm{' '}
            {Math.max(0, item.submittedCount - item.gradedCount)}
          </small>
        )}
      </div>
      {status && (
        <span className={`completion ${status.ok === true ? 'done' : status.ok === false ? 'late' : ''}`}>
          {status.ok ? '✓ ' : ''}
          {status.text}
        </span>
      )}
      {editMode && onDelete && (
        <button className="icon-button" aria-label={`Xóa ${entry.name}`} title="Xóa" onClick={onDelete}>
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
    </li>
  );
}

function SectionMenu({ topic, first, last, busy, onEdit, onMove, onToggle, onDelete }) {
  const [open, setOpen] = useState(false);
  const pick = fn => () => {
    setOpen(false);
    fn();
  };
  return (
    <div
      className="dropdown section-menu"
      onBlur={event => !event.currentTarget.contains(event.relatedTarget) && setOpen(false)}
    >
      <button
        className="icon-button"
        aria-label={`Chỉnh sửa ${topic.name}`}
        aria-expanded={open}
        disabled={busy}
        onClick={() => setOpen(!open)}
      >
        ⋮
      </button>
      {open && (
        <div className="dropdown-menu right" role="menu">
          <button role="menuitem" onClick={pick(onEdit)}>
            Sửa chủ đề và điều kiện mở
          </button>
          {!first && (
            <button role="menuitem" onClick={pick(() => onMove(-1))}>
              Chuyển lên trên
            </button>
          )}
          {!last && (
            <button role="menuitem" onClick={pick(() => onMove(1))}>
              Chuyển xuống dưới
            </button>
          )}
          <button role="menuitem" onClick={pick(onToggle)}>
            {topic.isHidden ? 'Hiện cho sinh viên' : 'Ẩn khỏi sinh viên'}
          </button>
          <button role="menuitem" className="danger" onClick={pick(onDelete)}>
            Xóa chủ đề
          </button>
        </div>
      )}
    </div>
  );
}

// Form "Sửa chủ đề" giống Moodle: tên, tóm tắt, hiển thị và Hạn chế truy cập (ngày giờ, điểm đề kiểm tra).
function SectionEditor({ course, topic, quizzes, token, onDone }) {
  const [form, setForm] = useState({
    name: topic.name,
    summary: topic.summary || '',
    isHidden: topic.isHidden,
    from: toLocalInput(topic.availableFrom),
    until: toLocalInput(topic.availableUntil),
    quizId: topic.requiredQuizId ? String(topic.requiredQuizId) : '',
    score: topic.requiredScore ?? 5,
  });
  const action = useAction();
  const set = patch => setForm(previous => ({ ...previous, ...patch }));
  async function save(event) {
    event.preventDefault();
    const result = await action.run(async () => {
      if (!form.name.trim()) throw new Error('Nhập tên chủ đề.');
      if (form.from && form.until && new Date(form.from) >= new Date(form.until))
        throw new Error('Thời điểm mở phải trước thời điểm đóng.');
      if (form.name.trim() !== topic.name)
        await api(`/api/courses/${course.id}/topics/${topic.id}`, {
          token,
          method: 'PUT',
          body: { name: form.name.trim() },
        });
      await api(`/api/courses/${course.id}/topics/${topic.id}/settings`, {
        token,
        method: 'PUT',
        body: {
          summary: form.summary,
          isHidden: form.isHidden,
          availableFrom: fromLocalInput(form.from),
          availableUntil: fromLocalInput(form.until),
          requiredQuizId: form.quizId ? Number(form.quizId) : null,
          requiredScore: form.quizId ? Number(form.score) : null,
        },
      });
    });
    if (result.ok) onDone(true);
  }
  return (
    <form className="section-editor" onSubmit={save}>
      <Notice {...action} />
      <fieldset disabled={action.busy}>
        <legend>Thông tin chủ đề</legend>
        <Field label="Tên chủ đề">
          <input
            required
            maxLength={150}
            value={form.name}
            onChange={event => set({ name: event.target.value })}
          />
        </Field>
        <Field label="Tóm tắt">
          <textarea
            rows={4}
            maxLength={2000}
            value={form.summary}
            onChange={event => set({ summary: event.target.value })}
          />
        </Field>
        <Field label="Hiển thị">
          <select
            value={form.isHidden ? 'hide' : 'show'}
            onChange={event => set({ isHidden: event.target.value === 'hide' })}
          >
            <option value="show">Hiện với sinh viên</option>
            <option value="hide">Ẩn với sinh viên</option>
          </select>
        </Field>
      </fieldset>
      <fieldset disabled={action.busy}>
        <legend>Điều kiện mở</legend>
        <p className="muted small">
          Sinh viên chỉ mở được chủ đề khi thỏa mọi điều kiện đã điền. Để trống nếu không giới hạn.
        </p>
        <div className="form-grid-2">
          <Field label="Ngày: từ">
            <input
              type="datetime-local"
              value={form.from}
              onChange={event => set({ from: event.target.value })}
            />
          </Field>
          <Field label="Ngày: trước">
            <input
              type="datetime-local"
              value={form.until}
              onChange={event => set({ until: event.target.value })}
            />
          </Field>
          <Field label="Điểm: đề kiểm tra phải đạt">
            <select value={form.quizId} onChange={event => set({ quizId: event.target.value })}>
              <option value="">Không yêu cầu</option>
              {quizzes.map(quiz => (
                <option key={quiz.id} value={quiz.id}>
                  {quiz.title}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Điểm tối thiểu (thang 10)">
            <input
              type="number"
              min={0}
              max={10}
              step={0.25}
              disabled={!form.quizId}
              value={form.score}
              onChange={event => set({ score: event.target.value })}
            />
          </Field>
        </div>
      </fieldset>
      <div className="form-actions">
        <button className="btn primary">Lưu thay đổi</button>
        <button type="button" className="btn secondary" onClick={() => onDone(false)}>
          Hủy
        </button>
      </div>
    </form>
  );
}

const CHOOSER = {
  assignment: ['Bài tập', 'Giao bài, nhận bài nộp dạng tệp hoặc văn bản, chấm điểm và nhận xét.', 'activity'],
  quiz: [
    'Đề kiểm tra',
    'Đề trắc nghiệm từ ngân hàng câu hỏi: giới hạn thời gian, số lượt làm, chấm tự động.',
    'activity',
  ],
  file: [
    'Tệp',
    'Tải lên học liệu PDF, Word, PowerPoint, TXT hoặc Markdown; dùng để sinh câu hỏi bằng AI.',
    'resource',
  ],
  url: ['URL', 'Liên kết tới trang web hoặc video YouTube.', 'resource'],
};

function ActivityChooser({ types, onPick, onClose }) {
  const [filter, setFilter] = useState('all');
  useEffect(() => {
    const onKey = event => event.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);
  const shown = types.filter(type => filter === 'all' || CHOOSER[type][2] === filter);
  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div
        className="modal"
        role="dialog"
        aria-modal="true"
        aria-label="Thêm nội dung"
        onClick={event => event.stopPropagation()}
      >
        <div className="modal-head">
          <h3>Thêm nội dung</h3>
          <button className="icon-button" aria-label="Đóng" onClick={onClose}>
            ✕
          </button>
        </div>
        <div className="chooser-tabs">
          {[
            ['all', 'Tất cả'],
            ['activity', 'Bài đánh giá'],
            ['resource', 'Tài liệu'],
          ].map(([key, label]) => (
            <button key={key} className={filter === key ? 'active' : ''} onClick={() => setFilter(key)}>
              {label}
            </button>
          ))}
        </div>
        <div className="chooser-grid">
          {shown.map(type => (
            <button key={type} className="chooser-item" onClick={() => onPick(type)}>
              <ActivityIcon type={type} />
              <b>{CHOOSER[type][0]}</b>
              <small>{CHOOSER[type][1]}</small>
            </button>
          ))}
        </div>
      </div>
    </div>
  );
}

// ---------- Trang của từng hoạt động
function ActivityView({ activity, course, data, token, role, onBack, onOpen, onChange }) {
  const lecturer = role === 'Lecturer';
  const { type, id } = activity;
  const topicName = topicId => data.topics.find(topic => topic.id === topicId)?.name || 'Chung';
  const header = (activityType, title, topicId) => (
    <div className="activity-header">
      <button className="link-button back" onClick={onBack}>
        Nội dung khóa học
      </button>
      <div className="activity-title">
        <ActivityIcon type={activityType} />
        <div>
          <small className="muted">{topicId === undefined ? '' : topicName(topicId)}</small>
          <h2>{title}</h2>
        </div>
      </div>
    </div>
  );
  if (type === 'announcements')
    return (
      <>
        {header('announcements', 'Thông báo')}
        <CourseAnnouncements courseId={course.id} token={token} role={role} />
      </>
    );
  if (type === 'forum')
    return (
      <>
        {header('forum', 'Diễn đàn thảo luận')}
        <CourseForum courseId={course.id} token={token} role={role} />
      </>
    );
  if (type.startsWith('new-')) {
    if (!lecturer) return <Empty>Chỉ giảng viên thêm được hoạt động.</Empty>;
    const kind = type.slice(4);
    const topicId = id || '';
    const done = () => {
      onChange();
      onBack();
    };
    return (
      <>
        {header(
          kind,
          `Thêm ${CHOOSER[kind]?.[0].toLowerCase() || 'hoạt động'} vào ${topicName(topicId || null)}`
        )}
        {kind === 'assignment' && (
          <Panel title="Cài đặt bài tập">
            <AssignmentForm
              courseId={course.id}
              token={token}
              topics={data.topics}
              defaultTopicId={topicId}
              onSaved={done}
              onCancel={onBack}
            />
          </Panel>
        )}
        {kind === 'quiz' && (
          <LecturerQuizzes
            courseId={course.id}
            token={token}
            quizzes={data.quizzes}
            questions={data.questions}
            topics={data.topics}
            defaultTopicId={topicId}
            createOnly
            onChange={onChange}
          />
        )}
        {kind === 'file' && (
          <MaterialUpload
            courseId={course.id}
            token={token}
            topics={data.topics}
            topicId={topicId}
            onDone={done}
          />
        )}
        {kind === 'url' && (
          <ResourceForm
            courseId={course.id}
            token={token}
            topics={data.topics}
            topicId={topicId}
            onDone={done}
          />
        )}
      </>
    );
  }
  if (type === 'assignment') {
    const assignment = data.assignments.find(item => item.id === id);
    if (!assignment) return <Missing onBack={onBack} />;
    if (role === 'Admin')
      return (
        <>
          {header('assignment', assignment.title, assignment.topicId ?? null)}
          <AdminActivitySummary
            rows={[
              ['Mở nộp', assignment.allowFrom ? moodleDate(assignment.allowFrom) : 'Ngay khi đăng'],
              ['Hạn chót', moodleDate(assignment.dueAt)],
              ['Khóa nộp', assignment.cutoffAt ? moodleDate(assignment.cutoffAt) : 'Không khóa'],
              ['Học viên / đã nộp', `${assignment.studentCount ?? 0} / ${assignment.submittedCount ?? 0}`],
              ['Đã chấm', assignment.gradedCount ?? 0],
            ]}
            description={assignment.description}
          />
        </>
      );
    return (
      <>
        {header('assignment', assignment.title, assignment.topicId ?? null)}
        <AssignmentView
          assignment={assignment}
          course={course}
          data={data}
          token={token}
          lecturer={lecturer}
          onChange={onChange}
        />
      </>
    );
  }
  if (type === 'quiz') {
    const quiz = data.quizzes.find(item => item.id === id);
    if (!quiz) return <Missing onBack={onBack} />;
    return (
      <>
        {header('quiz', quiz.title, quiz.topicId ?? null)}
        {role === 'Admin' ? (
          <AdminActivitySummary
            rows={[
              [
                'Trạng thái',
                { Draft: 'Bản nháp', Published: 'Đang mở', Closed: 'Đã đóng' }[quiz.status] || quiz.status,
              ],
              ['Số câu', quiz.questionCount ?? '—'],
              ['Cấu hình', settingsSummary(quiz.settings) || 'Mặc định'],
            ]}
            description={quiz.description}
          />
        ) : lecturer ? (
          <LecturerQuizzes
            key={quiz.id}
            courseId={course.id}
            token={token}
            quizzes={[quiz]}
            questions={data.questions}
            topics={data.topics}
            single
            onChange={onChange}
          />
        ) : (
          <StudentQuizzes token={token} quizzes={[quiz]} />
        )}
      </>
    );
  }
  if (type === 'file') {
    const material = data.materials.find(item => item.id === id);
    if (!material) return <Missing onBack={onBack} />;
    return (
      <>
        {header('file', material.title || material.originalFileName, material.topicId)}
        <Panel title="Tệp học liệu">
          <MaterialList
            materials={[material]}
            topics={data.topics}
            token={token}
            role={role}
            onChange={onChange}
            onGenerate={() =>
              document.getElementById('ai-generation')?.scrollIntoView({ behavior: 'smooth' })
            }
          />
        </Panel>
        {role !== 'Admin' && (
          <MaterialSummaries courseId={course.id} token={token} role={role} materials={[material]} />
        )}
        {lecturer && (
          <AiGeneration
            token={token}
            materials={data.materials}
            onChange={onChange}
            materialId={String(material.id)}
            onSelectMaterial={() => {}}
          />
        )}
      </>
    );
  }
  if (type === 'url') {
    const resource = data.resources.find(item => item.id === id);
    if (!resource) return <Missing onBack={onBack} />;
    return (
      <>
        {header('url', resource.title, resource.topicId)}
        <section className="block">
          {resource.description && <p className="pre-line">{resource.description}</p>}
          {resource.embedUrl ? (
            <div className="video-frame">
              <iframe
                src={resource.embedUrl}
                title={resource.title}
                allow="encrypted-media; picture-in-picture"
                allowFullScreen
              />
            </div>
          ) : (
            <p>
              Nhấn vào liên kết để mở tài nguyên:{' '}
              <a href={resource.url} target="_blank" rel="noreferrer noopener">
                {resource.url}
              </a>
            </p>
          )}
        </section>
      </>
    );
  }
  return <Missing onBack={onBack} />;
}

function Missing({ onBack }) {
  return (
    <section className="block">
      <p>
        Không tìm thấy hoạt động này, hoặc bạn chưa được phép truy cập (chủ đề đang bị hạn chế hoặc đã bị
        xóa).
      </p>
      <button className="btn secondary" onClick={onBack}>
        Quay lại khóa học
      </button>
    </section>
  );
}

// Quản trị viên xem hoạt động ở chế độ chỉ đọc: không nộp bài, không làm Quiz, không chấm.
function AdminActivitySummary({ rows, description }) {
  return (
    <section className="block">
      <table className="status-table">
        <tbody>
          {rows.map(([label, value]) => (
            <tr key={label}>
              <th>{label}</th>
              <td>{value}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {description ? <p className="pre-line">{description}</p> : <p className="muted">Không có mô tả.</p>}
      <p className="muted small">Chế độ xem của quản trị viên: không nộp bài, làm Quiz hay chấm điểm.</p>
    </section>
  );
}

function AssignmentView({ assignment, course, data, token, lecturer, onChange }) {
  const [mode, setMode] = useState('');
  const mine = assignment.mySubmission;
  return (
    <>
      <section className="block">
        <div className="activity-dates large">
          {assignment.allowFrom && (
            <span>
              <b>Mở:</b> {moodleDate(assignment.allowFrom)}
            </span>
          )}
          <span>
            <b>Hạn chót:</b> {moodleDate(assignment.dueAt)}
          </span>
          {assignment.cutoffAt && (
            <span>
              <b>Khóa nộp:</b> {moodleDate(assignment.cutoffAt)}
            </span>
          )}
        </div>
        {assignment.description ? (
          <p className="pre-line">{assignment.description}</p>
        ) : (
          <p className="muted">Không có mô tả.</p>
        )}
      </section>
      {lecturer ? (
        <>
          <section className="block">
            <h3>Tổng quan chấm điểm</h3>
            <table className="status-table">
              <tbody>
                <tr>
                  <th>Học viên</th>
                  <td>{assignment.studentCount}</td>
                </tr>
                <tr>
                  <th>Đã nộp</th>
                  <td>{assignment.submittedCount}</td>
                </tr>
                <tr>
                  <th>Cần chấm</th>
                  <td>{Math.max(0, assignment.submittedCount - assignment.gradedCount)}</td>
                </tr>
                <tr>
                  <th>Thời gian còn lại</th>
                  <td>{remaining(assignment.dueAt)}</td>
                </tr>
              </tbody>
            </table>
            <div className="form-actions">
              <button className="btn primary" onClick={() => setMode(mode === 'grade' ? '' : 'grade')}>
                Xem tất cả bài nộp
              </button>
              <button className="btn secondary" onClick={() => setMode(mode === 'edit' ? '' : 'edit')}>
                Sửa cài đặt
              </button>
            </div>
          </section>
          {mode === 'edit' && (
            <Panel title="Sửa cài đặt bài tập">
              <AssignmentForm
                courseId={course.id}
                token={token}
                topics={data.topics}
                initial={assignment}
                onSaved={() => {
                  setMode('');
                  onChange();
                }}
                onCancel={() => setMode('')}
              />
            </Panel>
          )}
          {mode === 'grade' && (
            <GradingTable
              token={token}
              assignment={assignment}
              onChange={onChange}
              close={() => setMode('')}
            />
          )}
        </>
      ) : (
        <section className="block">
          <h3>Trạng thái bài nộp</h3>
          <table className="status-table">
            <tbody>
              <tr>
                <th>Trạng thái bài nộp</th>
                <td className={mine ? 'ok' : ''}>
                  {mine ? SUBMISSION_STATUS[mine.status] || 'Đã nộp để chấm điểm' : 'Chưa có bài nộp'}
                </td>
              </tr>
              <tr>
                <th>Trạng thái chấm điểm</th>
                <td className={mine?.grade != null ? 'ok' : ''}>
                  {mine?.grade != null ? 'Đã chấm điểm' : 'Chưa chấm điểm'}
                </td>
              </tr>
              <tr>
                <th>Thời gian còn lại</th>
                <td className={!mine && apiTimestamp(assignment.dueAt) < Date.now() ? 'late' : ''}>
                  {mine ? `Đã nộp lúc ${formatTime(mine.submittedAt)}` : remaining(assignment.dueAt)}
                </td>
              </tr>
              {mine?.grade != null && (
                <tr>
                  <th>Điểm</th>
                  <td>
                    {mine.grade} / {assignment.maxGrade}
                  </td>
                </tr>
              )}
              {mine?.feedback && (
                <tr>
                  <th>Nhận xét</th>
                  <td className="pre-line">{mine.feedback}</td>
                </tr>
              )}
            </tbody>
          </table>
          {!assignment.canSubmit && assignment.submitBlockedReason && (
            <p className="alert">{assignment.submitBlockedReason}</p>
          )}
          <SubmitBox assignment={assignment} token={token} onChange={onChange} hideDescription />
        </section>
      )}
      {lecturer && <p className="muted small">{deadlineText(assignment)}</p>}
    </>
  );
}

function MaterialUpload({ courseId, token, topics, topicId, onDone }) {
  const policy = useLoad(signal => api('/api/materials/upload-policy', { token, signal }), [token]);
  const [target, setTarget] = useState(String(topicId || topics[0]?.id || ''));
  const [file, setFile] = useState(null);
  const action = useAction();
  async function upload(event) {
    event.preventDefault();
    const result = await action.run(async () => {
      const error = validateUpload(file, policy.data.maxUploadBytes, policy.data.extensions);
      if (error) throw new Error(error);
      if (!target) throw new Error('Chọn chủ đề.');
      const body = new FormData();
      body.append('file', file);
      body.append('topicId', target);
      await api(`/api/courses/${courseId}/materials`, { token, method: 'POST', formData: body });
    });
    if (result.ok) onDone();
  }
  return (
    <Panel title="Tải lên tệp">
      <Notice {...action} />
      <LoadState resource={policy}>
        {policy.data && (
          <form onSubmit={upload}>
            <fieldset className="form-rows" disabled={action.busy}>
              <Field label="Chủ đề">
                <select required value={target} onChange={event => setTarget(event.target.value)}>
                  {topics.map(topic => (
                    <option key={topic.id} value={topic.id}>
                      {topic.name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field
                label={`Chọn tệp (${policy.data.extensions.join(', ')} · tối đa ${formatFileSize(policy.data.maxUploadBytes)})`}
              >
                <input
                  required
                  type="file"
                  accept={policy.data.extensions.join(',')}
                  onChange={event => setFile(event.target.files?.[0] || null)}
                />
              </Field>
              <div className="form-actions">
                <button className="btn primary">
                  {action.busy ? 'Đang tải và trích xuất…' : 'Lưu và quay lại khóa học'}
                </button>
              </div>
            </fieldset>
          </form>
        )}
      </LoadState>
    </Panel>
  );
}

function ResourceForm({ courseId, token, topics, topicId, onDone }) {
  const [form, setForm] = useState({
    topicId: String(topicId || topics[0]?.id || ''),
    title: '',
    url: '',
    description: '',
  });
  const action = useAction();
  async function save(event) {
    event.preventDefault();
    const result = await action.run(async () => {
      if (!form.topicId) throw new Error('Chọn chủ đề.');
      await api(`/api/courses/${courseId}/resources`, {
        token,
        method: 'POST',
        body: { ...form, topicId: Number(form.topicId) },
      });
    });
    if (result.ok) onDone();
  }
  return (
    <Panel title="Thêm URL">
      <Notice {...action} />
      <form onSubmit={save}>
        <fieldset className="form-rows" disabled={action.busy}>
          <Field label="Chủ đề">
            <select
              required
              value={form.topicId}
              onChange={e => setForm({ ...form, topicId: e.target.value })}
            >
              {topics.map(topic => (
                <option key={topic.id} value={topic.id}>
                  {topic.name}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Tên">
            <input
              required
              maxLength={200}
              value={form.title}
              onChange={e => setForm({ ...form, title: e.target.value })}
            />
          </Field>
          <Field label="URL bên ngoài (http/https; YouTube sẽ được nhúng)">
            <input
              required
              type="url"
              maxLength={1000}
              value={form.url}
              onChange={e => setForm({ ...form, url: e.target.value })}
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
          <div className="form-actions">
            <button className="btn primary">Lưu và quay lại khóa học</button>
          </div>
        </fieldset>
      </form>
    </Panel>
  );
}

function CourseSettings({ course, token, onSaved }) {
  const [form, setForm] = useState({
    title: course.title,
    description: course.description || '',
    category: course.category || '',
    semester: course.semester || '',
  });
  const action = useAction();
  async function save(event) {
    event.preventDefault();
    await action.run(async () => {
      if (!form.title.trim()) throw new Error('Nhập tên khóa học.');
      await api(`/api/courses/${course.id}`, { token, method: 'PUT', body: form });
      onSaved();
    }, 'Đã lưu cài đặt khóa học.');
  }
  return (
    <>
      <Panel title="Cài đặt khóa học">
        <Notice {...action} />
        <form onSubmit={save}>
          <fieldset className="form-rows" disabled={action.busy}>
            <Field label="Mã khóa học (không đổi được)">
              <input value={course.code} disabled />
            </Field>
            <Field label="Tên khóa học">
              <input
                required
                maxLength={150}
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
                value={form.semester}
                onChange={e => setForm({ ...form, semester: e.target.value })}
              />
            </Field>
            <Field label="Mô tả (hiện ở mục Chung)">
              <textarea
                rows={4}
                maxLength={2000}
                value={form.description}
                onChange={e => setForm({ ...form, description: e.target.value })}
              />
            </Field>
            <Field label="Mã tham gia (gửi cho sinh viên tự ghi danh)">
              <input value={course.joinCode || ''} readOnly onFocus={event => event.target.select()} />
            </Field>
            <div className="form-actions">
              <button className="btn primary">Lưu thay đổi</button>
            </div>
          </fieldset>
        </form>
      </Panel>
      <AiSettings courseId={course.id} token={token} />
      <CopyCourse courseId={course.id} token={token} />
    </>
  );
}
