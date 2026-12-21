import React, { useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import { formatTime } from '../utils.js';

export function AnnouncementItem({ item, actions }) {
  return (
    <article className="announcement">
      <header>
        <b>{item.title}</b>
        {item.isPinned && <Tag ok>Đã ghim</Tag>}
      </header>
      <small>
        {item.courseCode && `${item.courseCode} · `}
        {item.authorName} · {formatTime(item.createdAt)}
      </small>
      <p className="pre-line">{item.body}</p>
      {actions}
    </article>
  );
}

export function CourseAnnouncements({ courseId, token, role }) {
  const list = useLoad(
    signal => api(`/api/courses/${courseId}/announcements`, { token, signal }),
    [courseId, token]
  );
  const [form, setForm] = useState({ title: '', body: '', isPinned: false });
  const action = useAction();
  async function post(event) {
    event.preventDefault();
    await action.run(async () => {
      if (!form.title.trim() || !form.body.trim()) throw new Error('Nhập tiêu đề và nội dung.');
      await api(`/api/courses/${courseId}/announcements`, { token, method: 'POST', body: form });
      setForm({ title: '', body: '', isPinned: false });
      list.reload();
    }, 'Đã đăng thông báo cho cả lớp.');
  }
  async function togglePin(item) {
    await action.run(async () => {
      await api(`/api/announcements/${item.id}`, {
        token,
        method: 'PUT',
        body: { title: item.title, body: item.body, isPinned: !item.isPinned },
      });
      list.reload();
    });
  }
  async function remove(item) {
    if (!window.confirm(`Xóa thông báo "${item.title}"?`)) return;
    await action.run(async () => {
      await api(`/api/announcements/${item.id}`, { token, method: 'DELETE' });
      list.reload();
    }, 'Đã xóa thông báo.');
  }
  return (
    <Panel
      title="Thông báo"
      subtitle={
        role === 'Lecturer'
          ? 'Giống Announcements của Moodle: chỉ giảng viên đăng, sinh viên xem trên trang khóa học và Dashboard.'
          : 'Thông báo từ giảng viên của khóa học.'
      }
    >
      <Notice {...action} />
      {role === 'Lecturer' && (
        <form onSubmit={post}>
          <fieldset className="stack" disabled={action.busy}>
            <Field label="Tiêu đề">
              <input
                required
                maxLength={200}
                value={form.title}
                onChange={e => setForm({ ...form, title: e.target.value })}
              />
            </Field>
            <Field label="Nội dung">
              <textarea
                required
                rows={3}
                maxLength={10000}
                value={form.body}
                onChange={e => setForm({ ...form, body: e.target.value })}
              />
            </Field>
            <label className="checkboxline">
              <input
                type="checkbox"
                checked={form.isPinned}
                onChange={e => setForm({ ...form, isPinned: e.target.checked })}
              />
              <span>Ghim lên đầu</span>
            </label>
            <button className="btn primary">Đăng thông báo</button>
          </fieldset>
        </form>
      )}
      <LoadState resource={list}>
        {list.data && (
          <div className="stack section-gap">
            {list.data.length ? (
              list.data.map(item => (
                <AnnouncementItem
                  key={item.id}
                  item={item}
                  actions={
                    role === 'Lecturer' && (
                      <div className="actions">
                        <button className="mini" disabled={action.busy} onClick={() => togglePin(item)}>
                          {item.isPinned ? 'Bỏ ghim' : 'Ghim'}
                        </button>
                        <button className="mini" disabled={action.busy} onClick={() => remove(item)}>
                          Xóa
                        </button>
                      </div>
                    )
                  }
                />
              ))
            ) : (
              <Empty>Chưa có thông báo.</Empty>
            )}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}
