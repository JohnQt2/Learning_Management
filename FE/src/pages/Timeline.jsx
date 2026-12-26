import React from 'react';
import { api } from '../api.js';
import { Empty, LoadState, Panel, Tag, useLoad } from '../shared.jsx';
import { formatTime } from '../utils.js';
import { AnnouncementItem } from './Announcements.jsx';

const KIND = {
  Assignment: ['assignments', 'Bài tập'],
  QuizOpen: ['quizzes', 'Quiz'],
  QuizClose: ['quizzes', 'Quiz'],
  Grading: ['assignments', 'Chấm bài'],
};

// Timeline giống Dashboard của Moodle: việc sắp đến hạn trong 30 ngày tới và thông báo mới.
export function Timeline({ token, onOpenCourse }) {
  const timeline = useLoad(signal => api('/api/me/timeline', { token, signal }), [token]);
  return (
    <LoadState resource={timeline}>
      {timeline.data && (
        <>
          <Panel
            title="Timeline"
            subtitle="Hạn nộp bài tập, giờ mở/đóng Quiz và bài chờ chấm trong 30 ngày tới."
          >
            <div className="itemlist">
              {timeline.data.items.length ? (
                timeline.data.items.map(item => (
                  <div className="item" key={`${item.kind}-${item.refId}`}>
                    <div>
                      <b>{item.title}</b>
                      <small>
                        {item.courseCode} · {KIND[item.kind]?.[1] || item.kind} · {formatTime(item.when)}
                      </small>
                    </div>
                    <Tag ok={item.done ? true : item.overdue ? false : undefined}>{item.label}</Tag>
                    {onOpenCourse && (
                      <button
                        className="btn outline"
                        onClick={() => onOpenCourse(item.courseId, KIND[item.kind]?.[0] || 'content')}
                      >
                        Mở
                      </button>
                    )}
                  </div>
                ))
              ) : (
                <Empty>Không có việc nào sắp đến hạn.</Empty>
              )}
            </div>
          </Panel>
          {timeline.data.announcements.length > 0 && (
            <Panel title="Thông báo mới">
              <div className="stack">
                {timeline.data.announcements.map(item => (
                  <AnnouncementItem key={item.id} item={item} />
                ))}
              </div>
            </Panel>
          )}
        </>
      )}
    </LoadState>
  );
}
