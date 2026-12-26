import React, { useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import { formatTime, ROLES } from '../utils.js';

// Diễn đàn khóa học (Forum của Moodle): thành viên tạo chủ đề, trả lời; giảng viên ẩn bài vi phạm.
export function CourseForum({ courseId, token, role }) {
  const threads = useLoad(
    signal => api(`/api/courses/${courseId}/forum`, { token, signal }),
    [courseId, token]
  );
  const [form, setForm] = useState({ title: '', body: '' });
  const [openId, setOpenId] = useState(null);
  const action = useAction();
  async function create(event) {
    event.preventDefault();
    await action.run(async () => {
      const created = await api(`/api/courses/${courseId}/forum`, { token, method: 'POST', body: form });
      setForm({ title: '', body: '' });
      threads.reload();
      setOpenId(created.thread.id);
    }, 'Đã tạo chủ đề thảo luận.');
  }
  return (
    <>
      <Panel title="Diễn đàn khóa học" subtitle="Đặt câu hỏi, thảo luận với giảng viên và bạn học.">
        <Notice {...action} />
        <form onSubmit={create}>
          <fieldset className="stack" disabled={action.busy}>
            <Field label="Tiêu đề chủ đề mới">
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
            <button className="btn primary">Đăng chủ đề</button>
          </fieldset>
        </form>
        <LoadState resource={threads}>
          {threads.data && (
            <div className="itemlist section-gap">
              {threads.data.length ? (
                threads.data.map(thread => (
                  <div className="item" key={thread.id}>
                    <div>
                      <b>{thread.title}</b>
                      <small>
                        {thread.authorName} · {thread.replyCount} trả lời · hoạt động{' '}
                        {formatTime(thread.lastPostAt)}
                      </small>
                    </div>
                    {thread.isHidden && <Tag ok={false}>Đã ẩn</Tag>}
                    <button className="btn outline" onClick={() => setOpenId(thread.id)}>
                      Xem
                    </button>
                  </div>
                ))
              ) : (
                <Empty>Chưa có chủ đề thảo luận.</Empty>
              )}
            </div>
          )}
        </LoadState>
      </Panel>
      {openId && (
        <ThreadView
          key={openId}
          id={openId}
          token={token}
          role={role}
          onChange={threads.reload}
          close={() => setOpenId(null)}
        />
      )}
    </>
  );
}

function ThreadView({ id, token, role, onChange, close }) {
  const detail = useLoad(signal => api(`/api/forum/${id}`, { token, signal }), [id, token]);
  const [body, setBody] = useState('');
  const action = useAction();
  async function reply(event) {
    event.preventDefault();
    await action.run(async () => {
      await api(`/api/forum/${id}/posts`, { token, method: 'POST', body: { body } });
      setBody('');
      detail.reload();
      onChange();
    }, 'Đã gửi trả lời.');
  }
  async function hidePost(post) {
    await action.run(async () => {
      await api(`/api/forum-posts/${post.id}/hidden`, {
        token,
        method: 'PUT',
        body: { isHidden: !post.isHidden },
      });
      detail.reload();
    });
  }
  async function hideThread(thread) {
    await action.run(async () => {
      await api(`/api/forum/${thread.id}/hidden`, {
        token,
        method: 'PUT',
        body: { isHidden: !thread.isHidden },
      });
      detail.reload();
      onChange();
    });
  }
  const data = detail.data;
  return (
    <Panel title={data ? data.thread.title : 'Chủ đề thảo luận'}>
      <div className="actions">
        <button className="btn outline" onClick={close}>
          Đóng
        </button>
        {role === 'Lecturer' && data && (
          <button className="btn outline" disabled={action.busy} onClick={() => hideThread(data.thread)}>
            {data.thread.isHidden ? 'Hiện lại chủ đề' : 'Ẩn chủ đề'}
          </button>
        )}
      </div>
      <Notice {...action} />
      <LoadState resource={detail}>
        {data && (
          <div className="stack section-gap">
            {data.posts.map(post => (
              <article
                className={`forum-post ${post.authorRole === 'Lecturer' ? 'lecturer' : ''}`}
                key={post.id}
              >
                <header>
                  <b>{post.authorName}</b>
                  <Tag ok={post.authorRole === 'Lecturer'}>{ROLES[post.authorRole] || post.authorRole}</Tag>
                  <small>{formatTime(post.createdAt)}</small>
                  {post.isHidden && <Tag ok={false}>Đã ẩn</Tag>}
                </header>
                <p className="pre-line">
                  {post.isHidden && role === 'Student' ? 'Bài viết đã bị giảng viên ẩn.' : post.body}
                </p>
                {role === 'Lecturer' && (
                  <button className="mini" disabled={action.busy} onClick={() => hidePost(post)}>
                    {post.isHidden ? 'Hiện lại' : 'Ẩn bài viết'}
                  </button>
                )}
              </article>
            ))}
            {!data.thread.isHidden && (
              <form onSubmit={reply}>
                <fieldset className="stack" disabled={action.busy}>
                  <Field label="Trả lời">
                    <textarea
                      required
                      rows={3}
                      maxLength={10000}
                      value={body}
                      onChange={e => setBody(e.target.value)}
                    />
                  </Field>
                  <button className="btn primary">Gửi trả lời</button>
                </fieldset>
              </form>
            )}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}
