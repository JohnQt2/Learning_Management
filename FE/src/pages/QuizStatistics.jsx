import React from 'react';
import { api } from '../api.js';
import { Empty, LoadState, Panel, useLoad } from '../shared.jsx';
import { QUESTION_TYPES } from '../utils.js';

// Thống kê Quiz giống Moodle "Statistics": phân bố điểm, tỷ lệ đúng (độ khó) và độ phân biệt từng câu.
function discriminationLabel(value) {
  if (value == null) return 'Cần ≥ 4 lượt';
  if (value >= 0.4) return 'Tốt';
  if (value >= 0.2) return 'Khá';
  if (value >= 0) return 'Yếu';
  return 'Âm – xem lại câu';
}

export function QuizStatistics({ quizId, token, close }) {
  const stats = useLoad(
    signal => api(`/api/quizzes/${quizId}/statistics`, { token, signal }),
    [quizId, token]
  );
  const data = stats.data;
  const max = data ? Math.max(1, ...data.scoreDistribution) : 1;
  return (
    <Panel
      title={data ? `Thống kê: ${data.title}` : 'Thống kê bài kiểm tra'}
      subtitle="Tỷ lệ đúng càng thấp thì câu càng khó; độ phân biệt so nhóm 27% điểm cao với 27% điểm thấp."
    >
      <div className="actions">
        <button className="btn outline" onClick={close}>
          Đóng
        </button>
      </div>
      <LoadState resource={stats}>
        {data &&
          (data.attemptCount ? (
            <>
              <p>
                {data.attemptCount} lượt nộp của {data.studentCount} sinh viên · điểm trung bình{' '}
                <b>{data.averageScore}</b> · trung vị <b>{data.medianScore}</b>
              </p>
              <div className="histogram" aria-label="Phân bố điểm">
                {data.scoreDistribution.map((count, index) => (
                  <div
                    className="histogram-col"
                    key={index}
                    title={`${index}–${index + 1} điểm: ${count} lượt`}
                  >
                    <span className="histogram-count">{count || ''}</span>
                    <div className="histogram-bar" style={{ height: `${(count / max) * 100}%` }} />
                    <small>
                      {index}–{index + 1}
                    </small>
                  </div>
                ))}
              </div>
              <div className="table-scroll section-gap">
                <table className="gradebook">
                  <thead>
                    <tr>
                      <th>Câu hỏi</th>
                      <th>Loại</th>
                      <th>Tỷ lệ đúng</th>
                      <th>Độ phân biệt</th>
                      <th>Số lần chọn từng phương án</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.questions.map((q, index) => (
                      <tr key={q.questionId}>
                        <td>
                          <b>Câu {index + 1}.</b> {q.content}
                          <small>{q.topicName}</small>
                        </td>
                        <td>{QUESTION_TYPES[q.type] || q.type}</td>
                        <td>
                          <div className="meter" aria-label={`${q.facilityPercent}%`}>
                            <div style={{ width: `${q.facilityPercent}%` }} />
                          </div>
                          {q.facilityPercent}%
                        </td>
                        <td>
                          {q.discrimination ?? '—'}
                          <small>{discriminationLabel(q.discrimination)}</small>
                        </td>
                        <td className="left">
                          {q.options.map(o => (
                            <small key={o.optionId} className={o.isCorrect ? 'correct' : ''}>
                              {o.isCorrect ? '✓ ' : ''}
                              {o.content}: {o.chosen}
                            </small>
                          ))}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          ) : (
            <Empty>Chưa có lượt nộp nào.</Empty>
          ))}
      </LoadState>
    </Panel>
  );
}
