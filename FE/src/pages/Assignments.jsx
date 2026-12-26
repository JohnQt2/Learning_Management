import React, { useState } from 'react';
import { api, downloadFile } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import {
  apiTimestamp,
  formatBytes,
  formatTime,
  fromLocalInput,
  SUBMISSION_STATUS,
  toLocalInput,
} from '../utils.js';

const MB = 1_000_000;
const emptyForm = () => {
  const due = new Date(Date.now() + 7 * 24 * 3600 * 1000);
  due.setHours(23, 59, 0, 0);
  return {
    topicId: '',
    title: '',
    description: '',
    allowFrom: '',
    dueAt: toLocalInput(due.toISOString()),
    cutoffAt: '',
    allowFile: true,
    allowText: false,
    maxFiles: 1,
    maxMb: 5,
    maxGrade: 10,
  };
};
const formFrom = assignment => ({
  topicId: assignment.topicId ? String(assignment.topicId) : '',
  title: assignment.title,
  description: assignment.description || '',
  allowFrom: toLocalInput(assignment.allowFrom),
  dueAt: toLocalInput(assignment.dueAt),
  cutoffAt: toLocalInput(assignment.cutoffAt),
  allowFile: assignment.allowFile,
  allowText: assignment.allowText,
  maxFiles: assignment.maxFiles,
  maxMb: Math.round((assignment.maxBytes / MB) * 10) / 10,
  maxGrade: assignment.maxGrade,
});

export function deadlineText(assignment) {
  const parts = [`Hạn nộp: ${formatTime(assignment.dueAt)}`];
  if (assignment.cutoffAt) parts.push(`khóa nộp: ${formatTime(assignment.cutoffAt)}`);
  if (assignment.allowFrom) parts.push(`mở nộp: ${formatTime(assignment.allowFrom)}`);
  return parts.join(' · ');
}

export function AssignmentForm({ courseId, token, topics, initial, onSaved, onCancel, defaultTopicId = '' }) {
  const fresh = () => ({ ...emptyForm(), topicId: defaultTopicId ? String(defaultTopicId) : '' });
  const [form, setForm] = useState(initial ? formFrom(initial) : fresh);
  const action = useAction();
  const set = patch => setForm(previous => ({ ...previous, ...patch }));
  async function submit(event) {
    event.preventDefault();
    await action.run(
      async () => {
        if (!form.title.trim()) throw new Error('Nhập tên bài tập.');
        const dueAt = fromLocalInput(form.dueAt);
        if (!dueAt) throw new Error('Nhập hạn nộp.');
        const body = {
          courseId,
          topicId: form.topicId ? Number(form.topicId) : null,
          title: form.title,
          description: form.description,
          allowFrom: fromLocalInput(form.allowFrom),
          dueAt,
          cutoffAt: fromLocalInput(form.cutoffAt),
          allowFile: form.allowFile,
          allowText: form.allowText,
          maxFiles: Number(form.maxFiles),
          maxBytes: Math.round(Number(form.maxMb) * MB),
          maxGrade: Number(form.maxGrade),
        };
        const saved = initial
          ? await api(`/api/assignments/${initial.id}`, { token, method: 'PUT', body })
          : await api('/api/assignments', { token, method: 'POST', body });
        if (!initial) setForm(fresh());
        onSaved(saved);
      },
      initial ? 'Đã lưu bài tập.' : 'Đã giao bài tập cho lớp.'
    );
  }
  return (
    <form onSubmit={submit} className="section-gap">
      <Notice {...action} />
      <fieldset className="formgrid" disabled={action.busy}>
        <Field label="Tên bài tập">
          <input required maxLength={200} value={form.title} onChange={e => set({ title: e.target.value })} />
        </Field>
        <Field label="Chủ đề">
          <select value={form.topicId} onChange={e => set({ topicId: e.target.value })}>
            <option value="">Không gắn chủ đề</option>
            {topics.map(topic => (
              <option key={topic.id} value={topic.id}>
                {topic.name}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Mô tả, yêu cầu">
          <textarea
            rows={3}
            maxLength={10000}
            value={form.description}
            onChange={e => set({ description: e.target.value })}
          />
        </Field>
        <Field label="Mở nộp từ (để trống = mở ngay)">
          <input
            type="datetime-local"
            value={form.allowFrom}
            onChange={e => set({ allowFrom: e.target.value })}
          />
        </Field>
        <Field label="Hạn nộp">
          <input
            required
            type="datetime-local"
            value={form.dueAt}
            onChange={e => set({ dueAt: e.target.value })}
          />
        </Field>
        <Field label="Khóa nộp hẳn (cut-off, để trống = vẫn nhận nộp muộn)">
          <input
            type="datetime-local"
            value={form.cutoffAt}
            onChange={e => set({ cutoffAt: e.target.value })}
          />
        </Field>
        <label className="checkboxline">
          <input
            type="checkbox"
            checked={form.allowFile}
            onChange={e => set({ allowFile: e.target.checked })}
          />
          <span>Nộp tệp</span>
        </label>
        <label className="checkboxline">
          <input
            type="checkbox"
            checked={form.allowText}
            onChange={e => set({ allowText: e.target.checked })}
          />
          <span>Gõ văn bản trực tuyến</span>
        </label>
        <Field label="Số tệp tối đa">
          <input
            type="number"
            min={1}
            max={5}
            value={form.maxFiles}
            onChange={e => set({ maxFiles: e.target.value })}
          />
        </Field>
        <Field label="Dung lượng mỗi tệp (MB)">
          <input
            type="number"
            min={0.1}
            max={20}
            step={0.1}
            value={form.maxMb}
            onChange={e => set({ maxMb: e.target.value })}
          />
        </Field>
        <Field label="Điểm tối đa">
          <input
            type="number"
            min={1}
            max={1000}
            step={0.5}
            value={form.maxGrade}
            onChange={e => set({ maxGrade: e.target.value })}
          />
        </Field>
        <div className="actions">
          <button className="btn primary">{initial ? 'Lưu bài tập' : 'Giao bài tập'}</button>
          {onCancel && (
            <button className="btn outline" type="button" onClick={onCancel}>
              Hủy
            </button>
          )}
        </div>
      </fieldset>
    </form>
  );
}

export function LecturerAssignments({ courseId, token, topics }) {
  const list = useLoad(
    signal => api(`/api/courses/${courseId}/assignments`, { token, signal }),
    [courseId, token]
  );
  const [selected, setSelected] = useState(null);
  const [editing, setEditing] = useState(null);
  const action = useAction();
  async function remove(assignment) {
    if (!window.confirm(`Xóa bài tập "${assignment.title}"? Chỉ xóa được khi chưa có bài nộp.`)) return;
    await action.run(async () => {
      await api(`/api/assignments/${assignment.id}`, { token, method: 'DELETE' });
      if (selected === assignment.id) setSelected(null);
      list.reload();
    }, 'Đã xóa bài tập.');
  }
  return (
    <>
      <Panel
        title="Giao bài tập"
        subtitle="Giống Assignment của Moodle: giờ mở nộp, hạn nộp, hạn khóa, kiểu nộp, số tệp và dung lượng tối đa."
      >
        <AssignmentForm courseId={courseId} token={token} topics={topics} onSaved={() => list.reload()} />
      </Panel>
      <Panel title="Danh sách bài tập">
        <Notice {...action} />
        <LoadState resource={list}>
          {list.data && (
            <div className="itemlist">
              {list.data.length ? (
                list.data.map(assignment => (
                  <div className="item" key={assignment.id}>
                    <div>
                      <b>{assignment.title}</b>
                      <small>{deadlineText(assignment)}</small>
                      <small>
                        Đã nộp {assignment.submittedCount}/{assignment.studentCount} · đã chấm{' '}
                        {assignment.gradedCount} · điểm tối đa {assignment.maxGrade}
                      </small>
                    </div>
                    <div className="stack">
                      <button className="btn primary" onClick={() => setSelected(assignment.id)}>
                        Xem bài nộp & chấm
                      </button>
                      <button className="btn outline" onClick={() => setEditing(assignment)}>
                        Sửa
                      </button>
                      <button
                        className="btn outline"
                        disabled={action.busy}
                        onClick={() => remove(assignment)}
                      >
                        Xóa
                      </button>
                    </div>
                  </div>
                ))
              ) : (
                <Empty>Chưa có bài tập.</Empty>
              )}
            </div>
          )}
        </LoadState>
      </Panel>
      {editing && (
        <Panel title={`Sửa bài tập: ${editing.title}`}>
          <AssignmentForm
            key={editing.id}
            courseId={courseId}
            token={token}
            topics={topics}
            initial={editing}
            onSaved={() => {
              setEditing(null);
              list.reload();
            }}
            onCancel={() => setEditing(null)}
          />
        </Panel>
      )}
      {selected && (
        <GradingTable
          key={selected}
          token={token}
          assignment={list.data?.find(item => item.id === selected)}
          onChange={list.reload}
          close={() => setSelected(null)}
        />
      )}
    </>
  );
}

export function GradingTable({ token, assignment, onChange, close }) {
  const rows = useLoad(
    signal => api(`/api/assignments/${assignment.id}/submissions`, { token, signal }),
    [assignment.id, token]
  );
  const action = useAction();
  return (
    <Panel
      title={`Bài nộp: ${assignment.title}`}
      subtitle={`${deadlineText(assignment)} · chấm theo thang ${assignment.maxGrade}`}
    >
      <div className="actions">
        <button
          className="btn outline"
          disabled={action.busy || !assignment.submittedCount}
          onClick={() =>
            action.run(() =>
              downloadFile(
                `/api/assignments/${assignment.id}/submissions/zip`,
                token,
                `bai_nop_${assignment.id}.zip`
              )
            )
          }
        >
          Tải tất cả bài nộp (ZIP)
        </button>
        <button className="btn outline" onClick={close}>
          Đóng
        </button>
      </div>
      <Notice {...action} />
      <LoadState resource={rows}>
        {rows.data && (
          <div className="itemlist">
            {rows.data.length ? (
              rows.data.map(row => (
                <GradeRow
                  key={row.studentId}
                  row={row}
                  token={token}
                  maxGrade={assignment.maxGrade}
                  onSaved={() => {
                    rows.reload();
                    onChange();
                  }}
                />
              ))
            ) : (
              <Empty>Khóa học chưa có sinh viên.</Empty>
            )}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}

function SubmissionFiles({ files, token }) {
  const action = useAction();
  if (!files?.length) return null;
  return (
    <div className="file-list">
      {files.map(file => (
        <button
          key={file.id}
          className="mini"
          type="button"
          disabled={action.busy}
          onClick={() =>
            action.run(() =>
              downloadFile(`/api/submission-files/${file.id}/download`, token, file.originalName)
            )
          }
        >
          {file.originalName} ({formatBytes(file.sizeBytes)})
        </button>
      ))}
      {action.error && <small className="error-text">{action.error}</small>}
    </div>
  );
}

function GradeRow({ row, token, maxGrade, onSaved }) {
  const submission = row.submission;
  const [grade, setGrade] = useState(submission?.grade ?? '');
  const [feedback, setFeedback] = useState(submission?.feedback ?? '');
  const action = useAction();
  async function aiDraft() {
    await action.run(async () => {
      const draft = await api(`/api/submissions/${submission.id}/ai-feedback`, { token, method: 'POST' });
      setFeedback(previous => (previous ? `${previous}\n\n${draft.text}` : draft.text));
    }, 'Đã chèn bản nháp nhận xét của AI. Hãy sửa trước khi lưu.');
  }
  async function save(event) {
    event.preventDefault();
    await action.run(async () => {
      await api(`/api/submissions/${submission.id}/grade`, {
        token,
        method: 'PUT',
        body: { grade: grade === '' ? null : Number(grade), feedback },
      });
      onSaved();
    }, 'Đã lưu điểm.');
  }
  return (
    <div className="item">
      <div>
        <b>{row.studentName}</b>
        <small>
          {row.username} · {row.email || 'Chưa có email'}
        </small>
        {submission ? (
          <>
            <small>
              {SUBMISSION_STATUS[submission.status] || submission.status} lúc{' '}
              {formatTime(submission.submittedAt)}
            </small>
            {submission.text && <p className="submission-text">{submission.text}</p>}
            <SubmissionFiles files={submission.files} token={token} />
          </>
        ) : (
          <small>Chưa nộp bài</small>
        )}
      </div>
      {submission ? (
        <form onSubmit={save} className="stack grade-form">
          <Notice {...action} />
          <fieldset className="stack" disabled={action.busy}>
            <Field label={`Điểm (0–${maxGrade})`}>
              <input
                type="number"
                min={0}
                max={maxGrade}
                step={0.25}
                value={grade}
                onChange={e => setGrade(e.target.value)}
              />
            </Field>
            <Field label="Nhận xét">
              <textarea
                rows={feedback.length > 120 ? 5 : 2}
                maxLength={5000}
                value={feedback}
                onChange={e => setFeedback(e.target.value)}
              />
            </Field>
            <div className="actions">
              <button className="btn primary">Lưu điểm</button>
              <button className="mini" type="button" onClick={aiDraft}>
                AI gợi ý nhận xét
              </button>
            </div>
          </fieldset>
        </form>
      ) : (
        <Tag ok={false}>Chưa nộp</Tag>
      )}
    </div>
  );
}

export function StudentAssignments({ courseId, token }) {
  const list = useLoad(
    signal => api(`/api/courses/${courseId}/assignments`, { token, signal }),
    [courseId, token]
  );
  const [openId, setOpenId] = useState(null);
  return (
    <Panel
      title="Bài tập"
      subtitle="Nộp tệp hoặc văn bản trước hạn. Còn hạn thì được nộp lại; bài đã chấm không sửa được."
    >
      <LoadState resource={list}>
        {list.data && (
          <div className="itemlist">
            {list.data.length ? (
              list.data.map(assignment => {
                const mine = assignment.mySubmission;
                const overdue = !mine && apiTimestamp(assignment.dueAt) < Date.now();
                return (
                  <div className="item column" key={assignment.id}>
                    <div className="item-row">
                      <div>
                        <b>{assignment.title}</b>
                        <small>{deadlineText(assignment)}</small>
                      </div>
                      <div className="stack">
                        <Tag ok={mine ? mine.status === 'Submitted' : overdue ? false : undefined}>
                          {mine
                            ? mine.grade != null
                              ? `Điểm ${mine.grade}/${assignment.maxGrade}`
                              : SUBMISSION_STATUS[mine.status]
                            : overdue
                              ? 'Quá hạn, chưa nộp'
                              : 'Chưa nộp'}
                        </Tag>
                        <button
                          className="btn outline"
                          onClick={() => setOpenId(openId === assignment.id ? null : assignment.id)}
                        >
                          {openId === assignment.id ? 'Thu gọn' : 'Xem & nộp bài'}
                        </button>
                      </div>
                    </div>
                    {openId === assignment.id && (
                      <SubmitBox assignment={assignment} token={token} onChange={list.reload} />
                    )}
                  </div>
                );
              })
            ) : (
              <Empty>Giảng viên chưa giao bài tập.</Empty>
            )}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}

export function SubmitBox({ assignment, token, onChange, hideDescription = false }) {
  const mine = assignment.mySubmission;
  const [text, setText] = useState(mine?.text || '');
  const [files, setFiles] = useState([]);
  const [inputKey, setInputKey] = useState(0);
  const action = useAction();
  async function submit(event) {
    event.preventDefault();
    await action.run(
      async () => {
        if (files.length > assignment.maxFiles)
          throw new Error(`Chỉ được nộp tối đa ${assignment.maxFiles} tệp.`);
        const tooBig = files.find(file => file.size > assignment.maxBytes);
        if (tooBig) throw new Error(`Tệp ${tooBig.name} vượt ${formatBytes(assignment.maxBytes)}.`);
        const formData = new FormData();
        if (assignment.allowText) formData.append('text', text);
        files.forEach(file => formData.append('files', file));
        await api(`/api/assignments/${assignment.id}/submission`, { token, method: 'POST', formData });
        setFiles([]);
        setInputKey(value => value + 1);
        onChange();
      },
      mine ? 'Đã nộp lại bài. Bài cũ đã được thay.' : 'Nộp bài thành công.'
    );
  }
  async function remove() {
    if (!window.confirm('Xóa bài đã nộp?')) return;
    await action.run(async () => {
      await api(`/api/assignments/${assignment.id}/submission`, { token, method: 'DELETE' });
      onChange();
    }, 'Đã xóa bài nộp.');
  }
  return (
    <div className="submit-box">
      {!hideDescription && assignment.description && <p className="pre-line">{assignment.description}</p>}
      <Notice {...action} />
      {mine && (
        <div className="stack">
          <small>
            Bài đã nộp lúc {formatTime(mine.submittedAt)} ({SUBMISSION_STATUS[mine.status]})
          </small>
          {mine.text && <p className="submission-text">{mine.text}</p>}
          <SubmissionFiles files={mine.files} token={token} />
          {mine.gradedAt && (
            <div className="feedback">
              <b>
                Điểm: {mine.grade ?? 'chưa có'}/{assignment.maxGrade}
              </b>
              {mine.feedback && <p className="pre-line">Nhận xét: {mine.feedback}</p>}
            </div>
          )}
        </div>
      )}
      {assignment.canSubmit ? (
        <form onSubmit={submit}>
          <fieldset className="stack" disabled={action.busy}>
            {assignment.allowText && (
              <Field label="Bài làm dạng văn bản">
                <textarea rows={5} maxLength={20000} value={text} onChange={e => setText(e.target.value)} />
              </Field>
            )}
            {assignment.allowFile && (
              <Field
                label={`Tệp bài làm (tối đa ${assignment.maxFiles} tệp, mỗi tệp ${formatBytes(assignment.maxBytes)}; PDF, DOCX, PPTX, XLSX, ZIP, ảnh, mã nguồn)`}
              >
                <input
                  key={inputKey}
                  type="file"
                  multiple={assignment.maxFiles > 1}
                  onChange={e => setFiles([...e.target.files])}
                />
              </Field>
            )}
            <div className="actions">
              <button className="btn primary">{mine ? 'Nộp lại (thay bài cũ)' : 'Nộp bài'}</button>
              {mine && (
                <button className="btn outline" type="button" onClick={remove}>
                  Xóa bài nộp
                </button>
              )}
            </div>
          </fieldset>
        </form>
      ) : (
        <p className="muted">{assignment.submitBlockedReason}</p>
      )}
    </div>
  );
}
