import React, { useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';

// Tài nguyên dạng liên kết hoặc video YouTube gắn vào chủ đề (URL resource của Moodle).
export function CourseResources({ courseId, token, role, topics }) {
  const list = useLoad(
    signal => api(`/api/courses/${courseId}/resources`, { token, signal }),
    [courseId, token]
  );
  const [form, setForm] = useState({ topicId: '', title: '', url: '', description: '' });
  const [playing, setPlaying] = useState(null);
  const action = useAction();
  async function add(event) {
    event.preventDefault();
    await action.run(async () => {
      if (!form.topicId) throw new Error('Chọn chủ đề.');
      await api(`/api/courses/${courseId}/resources`, {
        token,
        method: 'POST',
        body: { ...form, topicId: Number(form.topicId) },
      });
      setForm({ ...form, title: '', url: '', description: '' });
      list.reload();
    }, 'Đã thêm tài nguyên vào chủ đề.');
  }
  async function remove(item) {
    if (!window.confirm(`Xóa "${item.title}"?`)) return;
    await action.run(async () => {
      await api(`/api/resources/${item.id}`, { token, method: 'DELETE' });
      list.reload();
    }, 'Đã xóa tài nguyên.');
  }
  const topicName = id => topics.find(topic => topic.id === id)?.name || `Chủ đề #${id}`;
  return (
    <Panel title="Liên kết & video" subtitle="Trang tham khảo hoặc video YouTube gắn vào từng chủ đề.">
      <Notice {...action} />
      {role === 'Lecturer' && (
        <form onSubmit={add}>
          <fieldset className="formgrid" disabled={action.busy || !topics.length}>
            <Field label="Chủ đề">
              <select
                required
                value={form.topicId}
                onChange={e => setForm({ ...form, topicId: e.target.value })}
              >
                <option value="">Chọn chủ đề</option>
                {topics.map(topic => (
                  <option key={topic.id} value={topic.id}>
                    {topic.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="Tên hiển thị">
              <input
                required
                maxLength={200}
                value={form.title}
                onChange={e => setForm({ ...form, title: e.target.value })}
              />
            </Field>
            <Field label="Đường dẫn (https://…, YouTube sẽ được nhúng)">
              <input
                required
                type="url"
                maxLength={2000}
                value={form.url}
                onChange={e => setForm({ ...form, url: e.target.value })}
              />
            </Field>
            <Field label="Mô tả">
              <input
                maxLength={2000}
                value={form.description}
                onChange={e => setForm({ ...form, description: e.target.value })}
              />
            </Field>
            <button className="btn outline">Thêm liên kết</button>
          </fieldset>
        </form>
      )}
      <LoadState resource={list}>
        {list.data && (
          <div className="itemlist section-gap">
            {list.data.length ? (
              list.data.map(item => (
                <div className="item column" key={item.id}>
                  <div className="item-row">
                    <div>
                      <b>{item.title}</b>
                      <small>
                        {topicName(item.topicId)}
                        {item.description && ` · ${item.description}`}
                      </small>
                    </div>
                    <div className="stack">
                      <Tag ok={item.kind === 'Video'}>{item.kind === 'Video' ? 'Video' : 'Liên kết'}</Tag>
                      {item.embedUrl ? (
                        <button
                          className="btn outline"
                          onClick={() => setPlaying(playing === item.id ? null : item.id)}
                        >
                          {playing === item.id ? 'Ẩn video' : 'Xem video'}
                        </button>
                      ) : (
                        <a className="btn outline" href={item.url} target="_blank" rel="noopener noreferrer">
                          Mở liên kết
                        </a>
                      )}
                      {role === 'Lecturer' && (
                        <button className="btn outline" disabled={action.busy} onClick={() => remove(item)}>
                          Xóa
                        </button>
                      )}
                    </div>
                  </div>
                  {playing === item.id && item.embedUrl && (
                    <div className="video-frame">
                      <iframe
                        src={item.embedUrl}
                        title={item.title}
                        allow="accelerometer; encrypted-media; picture-in-picture"
                        allowFullScreen
                        referrerPolicy="strict-origin-when-cross-origin"
                      />
                    </div>
                  )}
                </div>
              ))
            ) : (
              <Empty>Chưa có liên kết hay video.</Empty>
            )}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}
