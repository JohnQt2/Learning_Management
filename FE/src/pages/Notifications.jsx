import React, { useEffect, useState } from 'react';
import { api } from '../api.js';
import { formatTime, NOTIFICATION_TABS } from '../utils.js';

// Chuông thông báo trong hệ thống (FR27): kiểm tra mỗi phút, bấm vào thông báo để mở đúng tab của khóa học.
export function NotificationBell({ token, onOpenCourse }) {
  const [data, setData] = useState({ unreadCount: 0, items: [] });
  const [open, setOpen] = useState(false);
  async function load() {
    try {
      setData(await api('/api/me/notifications', { token }));
    } catch {
      // Lỗi mạng tạm thời: giữ dữ liệu cũ, lần kiểm tra sau thử lại.
    }
  }
  useEffect(() => {
    load();
    const timer = setInterval(load, 60_000);
    return () => clearInterval(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token]);
  async function markAll() {
    await api('/api/me/notifications/read', { token, method: 'POST', body: { ids: null } });
    load();
  }
  async function openItem(item) {
    if (!item.isRead)
      await api('/api/me/notifications/read', { token, method: 'POST', body: { ids: [item.id] } });
    setOpen(false);
    load();
    if (item.courseId && onOpenCourse) onOpenCourse(item.courseId, NOTIFICATION_TABS[item.type] || 'content');
  }
  return (
    <div className="bell">
      <button
        className="btn outline"
        aria-expanded={open}
        aria-label={`Thông báo, ${data.unreadCount} chưa đọc`}
        onClick={() => setOpen(!open)}
      >
        <svg
          viewBox="0 0 24 24"
          width="20"
          height="20"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.7"
          strokeLinecap="round"
          strokeLinejoin="round"
          aria-hidden="true"
        >
          <path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4zM10 20a2 2 0 0 0 4 0" />
        </svg>
        <span>Thông báo</span>
        {data.unreadCount > 0 && <span className="badge">{data.unreadCount}</span>}
      </button>
      {open && (
        <div className="bell-menu" role="dialog" aria-label="Danh sách thông báo">
          <div className="bell-head">
            <b>Thông báo</b>
            <button className="mini" disabled={!data.unreadCount} onClick={markAll}>
              Đánh dấu đã đọc tất cả
            </button>
          </div>
          {data.items.length ? (
            data.items.map(item => (
              <button
                key={item.id}
                className={`bell-item ${item.isRead ? '' : 'unread'}`}
                onClick={() => openItem(item)}
              >
                <span>{item.message}</span>
                <small>{formatTime(item.createdAt)}</small>
              </button>
            ))
          ) : (
            <p className="muted">Chưa có thông báo.</p>
          )}
        </div>
      )}
    </div>
  );
}
