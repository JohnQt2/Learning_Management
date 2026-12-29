import React, { useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import { AI_FEATURES, fromLocalInput, toLocalInput } from '../utils.js';

// Giảng viên: thứ tự, tóm tắt, ẩn/hiện và điều kiện mở của từng chủ đề (FR19, FR31).
export function TopicSettings({ courseId, token, topics, quizzes, onChange }) {
  const action = useAction();
  const [editing, setEditing] = useState(null);
  async function move(index, delta) {
    const ids = topics.map(topic => topic.id);
    const target = index + delta;
    if (target < 0 || target >= ids.length) return;
    [ids[index], ids[target]] = [ids[target], ids[index]];
    await action.run(async () => {
      await api(`/api/courses/${courseId}/topics/order`, { token, method: 'PUT', body: { topicIds: ids } });
      onChange();
    });
  }
  return (
    <Panel
      title="Sắp xếp và cài đặt chủ đề"
      subtitle="Đổi thứ tự, viết tóm tắt, ẩn chủ đề đang soạn, hoặc chỉ mở theo ngày giờ / khi sinh viên đạt điểm Quiz."
    >
      <Notice {...action} />
      {topics.length ? (
        <div className="itemlist">
          {topics.map((topic, index) => (
            <div className="item column" key={topic.id}>
              <div className="item-row">
                <div>
                  <b>
                    {index + 1}. {topic.name}
                  </b>
                  {topic.summary && <small>{topic.summary}</small>}
                  <small>{restrictionText(topic, quizzes)}</small>
                </div>
                <div className="actions">
                  {topic.isHidden && <Tag ok={false}>Đang ẩn</Tag>}
                  <button
                    className="mini"
                    disabled={action.busy || index === 0}
                    onClick={() => move(index, -1)}
                    aria-label="Lên"
                  >
                    ↑
                  </button>
                  <button
                    className="mini"
                    disabled={action.busy || index === topics.length - 1}
                    onClick={() => move(index, 1)}
                    aria-label="Xuống"
                  >
                    ↓
                  </button>
                  <button
                    className="btn outline"
                    onClick={() => setEditing(editing === topic.id ? null : topic.id)}
                  >
                    {editing === topic.id ? 'Đóng' : 'Cài đặt'}
                  </button>
                </div>
              </div>
              {editing === topic.id && (
                <TopicSettingsForm
                  courseId={courseId}
                  token={token}
                  topic={topic}
                  quizzes={quizzes}
                  onSaved={() => {
                    setEditing(null);
                    onChange();
                  }}
                />
              )}
            </div>
          ))}
        </div>
      ) : (
        <Empty>Chưa có chủ đề.</Empty>
      )}
    </Panel>
  );
}

function restrictionText(topic, quizzes) {
  const parts = [];
  if (topic.availableFrom)
    parts.push(`mở từ ${new Date(toLocalInput(topic.availableFrom)).toLocaleString('vi-VN')}`);
  if (topic.availableUntil)
    parts.push(`đóng lúc ${new Date(toLocalInput(topic.availableUntil)).toLocaleString('vi-VN')}`);
  if (topic.requiredQuizId)
    parts.push(
      `cần ${topic.requiredScore} điểm Quiz "${quizzes.find(q => q.id === topic.requiredQuizId)?.title || topic.requiredQuizId}"`
    );
  return parts.length ? `Giới hạn: ${parts.join(', ')}` : 'Không giới hạn truy cập';
}

function TopicSettingsForm({ courseId, token, topic, quizzes, onSaved }) {
  const [form, setForm] = useState({
    summary: topic.summary || '',
    isHidden: topic.isHidden,
    availableFrom: toLocalInput(topic.availableFrom),
    availableUntil: toLocalInput(topic.availableUntil),
    requiredQuizId: topic.requiredQuizId ? String(topic.requiredQuizId) : '',
    requiredScore: topic.requiredScore ?? 5,
  });
  const action = useAction();
  async function save(event) {
    event.preventDefault();
    await action.run(async () => {
      await api(`/api/courses/${courseId}/topics/${topic.id}/settings`, {
        token,
        method: 'PUT',
        body: {
          summary: form.summary,
          isHidden: form.isHidden,
          availableFrom: fromLocalInput(form.availableFrom),
          availableUntil: fromLocalInput(form.availableUntil),
          requiredQuizId: form.requiredQuizId ? Number(form.requiredQuizId) : null,
          requiredScore: form.requiredQuizId ? Number(form.requiredScore) : null,
        },
      });
      onSaved();
    }, 'Đã lưu cài đặt chủ đề.');
  }
  return (
    <form onSubmit={save} className="submit-box">
      <Notice {...action} />
      <fieldset className="formgrid" disabled={action.busy}>
        <Field label="Tóm tắt chủ đề">
          <textarea
            rows={2}
            maxLength={2000}
            value={form.summary}
            onChange={e => setForm({ ...form, summary: e.target.value })}
          />
        </Field>
        <label className="checkboxline">
          <input
            type="checkbox"
            checked={form.isHidden}
            onChange={e => setForm({ ...form, isHidden: e.target.checked })}
          />
          <span>Ẩn với sinh viên</span>
        </label>
        <Field label="Mở từ">
          <input
            type="datetime-local"
            value={form.availableFrom}
            onChange={e => setForm({ ...form, availableFrom: e.target.value })}
          />
        </Field>
        <Field label="Đóng lúc">
          <input
            type="datetime-local"
            value={form.availableUntil}
            onChange={e => setForm({ ...form, availableUntil: e.target.value })}
          />
        </Field>
        <Field label="Chỉ mở khi đạt điểm Quiz">
          <select
            value={form.requiredQuizId}
            onChange={e => setForm({ ...form, requiredQuizId: e.target.value })}
          >
            <option value="">Không yêu cầu</option>
            {quizzes.map(quiz => (
              <option key={quiz.id} value={quiz.id}>
                {quiz.title}
              </option>
            ))}
          </select>
        </Field>
        {form.requiredQuizId && (
          <Field label="Điểm tối thiểu (thang 10)">
            <input
              type="number"
              min={0}
              max={10}
              step={0.25}
              value={form.requiredScore}
              onChange={e => setForm({ ...form, requiredScore: e.target.value })}
            />
          </Field>
        )}
        <button className="btn primary">Lưu cài đặt</button>
      </fieldset>
    </form>
  );
}

// Sinh viên: danh sách chủ đề với tóm tắt và lý do bị khóa.
export function TopicOverview({ topics }) {
  if (!topics.length) return null;
  return (
    <Panel
      title="Lộ trình chủ đề"
      subtitle="Chủ đề có khóa sẽ mở theo thời gian hoặc khi bạn đạt điểm Quiz yêu cầu."
    >
      <div className="itemlist">
        {topics.map((topic, index) => (
          <div className="item" key={topic.id}>
            <div>
              <b>
                {index + 1}. {topic.name}
              </b>
              {topic.summary && <small>{topic.summary}</small>}
            </div>
            <Tag ok={!topic.locked}>{topic.locked ? `🔒 ${topic.lockReason}` : 'Đang mở'}</Tag>
          </div>
        ))}
      </div>
    </Panel>
  );
}

// Tóm tắt học liệu bằng AI (FR34): giảng viên tạo, mọi thành viên xem khi tính năng được bật.
export function MaterialSummaries({ courseId, token, role, materials }) {
  const settings = useLoad(
    signal => api(`/api/courses/${courseId}/ai-settings`, { token, signal }),
    [courseId, token]
  );
  const [summaries, setSummaries] = useState({});
  const action = useAction();
  const enabled = settings.data?.features?.Summary && settings.data?.aiConfigured;
  async function view(material) {
    await action.run(async () => {
      const data = await api(`/api/materials/${material.id}/summary`, { token });
      setSummaries(previous => ({ ...previous, [material.id]: data }));
    });
  }
  async function generate(material) {
    await action.run(async () => {
      const data = await api(`/api/materials/${material.id}/summary`, { token, method: 'POST' });
      setSummaries(previous => ({ ...previous, [material.id]: data }));
    }, 'Đã tạo tóm tắt. Hãy đọc lại trước khi để sinh viên dùng.');
  }
  if (!settings.data || (!enabled && role !== 'Lecturer') || !materials.length) return null;
  return (
    <Panel
      title="Tóm tắt học liệu bằng AI"
      subtitle={
        enabled
          ? 'Tóm tắt do AI tạo từ văn bản trích xuất, có thể chưa chính xác.'
          : 'Tính năng đang tắt. Bật ở tab Cài đặt khóa học để dùng.'
      }
    >
      <Notice {...action} />
      {enabled && (
        <div className="itemlist">
          {materials.map(material => (
            <div className="item column" key={material.id}>
              <div className="item-row">
                <b>{material.title}</b>
                <div className="actions">
                  <button className="btn outline" disabled={action.busy} onClick={() => view(material)}>
                    Xem tóm tắt
                  </button>
                  {role === 'Lecturer' && (
                    <button
                      className="btn outline"
                      disabled={action.busy || !material.hasExtractedText}
                      onClick={() => generate(material)}
                    >
                      Tạo bằng AI
                    </button>
                  )}
                </div>
              </div>
              {summaries[material.id] && (
                <div className="ai-box">
                  <small>
                    {summaries[material.id].label}
                    {summaries[material.id].partialSource && ' · chỉ tóm tắt phần đầu tài liệu'}
                  </small>
                  <p className="pre-line">{summaries[material.id].summary}</p>
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </Panel>
  );
}

// Bật/tắt từng tính năng AI theo khóa học (FR37).
export function AiSettings({ courseId, token }) {
  const settings = useLoad(
    signal => api(`/api/courses/${courseId}/ai-settings`, { token, signal }),
    [courseId, token]
  );
  const action = useAction();
  async function toggle(feature, value) {
    await action.run(async () => {
      await api(`/api/courses/${courseId}/ai-settings`, {
        token,
        method: 'PUT',
        body: { features: { [feature]: value } },
      });
      settings.reload();
    }, 'Đã lưu cài đặt AI.');
  }
  return (
    <Panel
      title="Tính năng AI của khóa học"
      subtitle="Tính năng mới tắt mặc định. Nội dung AI luôn có nhãn; không gửi họ tên, MSSV, email cho AI."
    >
      <Notice {...action} />
      <LoadState resource={settings}>
        {settings.data && (
          <div className="stack">
            {!settings.data.aiConfigured && (
              <p className="muted">Máy chủ chưa bật AI nên các lựa chọn dưới đây chưa có tác dụng.</p>
            )}
            {Object.entries(AI_FEATURES).map(([key, label]) => (
              <label className="checkboxline" key={key}>
                <input
                  type="checkbox"
                  disabled={action.busy}
                  checked={!!settings.data.features[key]}
                  onChange={e => toggle(key, e.target.checked)}
                />
                <span>{label}</span>
              </label>
            ))}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}

// Sao chép nội dung sang khóa khác của cùng giảng viên (FR38).
export function CopyCourse({ courseId, token }) {
  const courses = useLoad(signal => api('/api/courses', { token, signal }), [token]);
  const [target, setTarget] = useState('');
  const action = useAction();
  async function copy() {
    if (!target) return;
    if (
      !window.confirm(
        'Sao chép chủ đề, học liệu, liên kết, câu hỏi, bài kiểm tra (về bản nháp) và bài tập sang khóa đã chọn? Bài tập giữ hạn nộp cũ, hãy đặt lại hạn cho lớp mới.'
      )
    )
      return;
    await action.run(
      () =>
        api(`/api/courses/${courseId}/copy`, {
          token,
          method: 'POST',
          body: { targetCourseId: Number(target) },
        }),
      r =>
        `Đã sao chép ${r.topics} chủ đề, ${r.materials} học liệu, ${r.resources} liên kết, ${r.questions} câu hỏi, ${r.quizzes} Quiz, ${r.assignments} bài tập.`
    );
  }
  const others = (courses.data || []).filter(course => course.id !== courseId);
  return (
    <Panel
      title="Sao chép nội dung sang khóa khác"
      subtitle="Dùng lại khóa này cho lớp hoặc học kỳ mới; không sao chép sinh viên, bài làm, điểm."
    >
      <Notice {...action} />
      <div className="actions">
        <select value={target} onChange={e => setTarget(e.target.value)} aria-label="Khóa học đích">
          <option value="">Chọn khóa học đích</option>
          {others.map(course => (
            <option key={course.id} value={course.id}>
              {course.code} – {course.title}
            </option>
          ))}
        </select>
        <button className="btn primary" disabled={action.busy || !target} onClick={copy}>
          Sao chép
        </button>
      </div>
    </Panel>
  );
}

// Ghi danh theo danh sách username hoặc email (FR32).
export function BulkEnroll({ courseId, token, onChange }) {
  const [text, setText] = useState('');
  const [rows, setRows] = useState(null);
  const action = useAction();
  const labels = {
    Enrolled: 'Đã ghi danh',
    AlreadyEnrolled: 'Đã có trong lớp',
    NotFound: 'Không tìm thấy',
    NotStudent: 'Không phải sinh viên',
    Locked: 'Tài khoản bị khóa',
  };
  async function submit(event) {
    event.preventDefault();
    await action.run(async () => {
      const identifiers = text
        .split(/[\n,;\t]+/)
        .map(x => x.trim())
        .filter(Boolean);
      setRows(
        await api(`/api/courses/${courseId}/students/bulk`, { token, method: 'POST', body: { identifiers } })
      );
      onChange();
    });
  }
  return (
    <Panel
      title="Ghi danh theo danh sách"
      subtitle="Dán username hoặc email sinh viên, mỗi dòng một người (có thể dán từ Excel)."
    >
      <Notice {...action} />
      <form onSubmit={submit}>
        <fieldset className="stack" disabled={action.busy}>
          <textarea
            rows={4}
            required
            value={text}
            onChange={e => setText(e.target.value)}
            placeholder={'sv001\nsv002@huce.edu.vn'}
          />
          <button className="btn primary">Ghi danh</button>
        </fieldset>
      </form>
      {rows && (
        <div className="itemlist section-gap">
          {rows.map(row => (
            <div className="item" key={row.identifier}>
              <div>
                <b>{row.identifier}</b>
                {row.fullName && <small>{row.fullName}</small>}
              </div>
              <Tag ok={row.status === 'Enrolled'}>{labels[row.status] || row.status}</Tag>
            </div>
          ))}
        </div>
      )}
    </Panel>
  );
}
