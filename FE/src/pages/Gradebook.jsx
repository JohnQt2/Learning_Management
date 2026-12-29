import React, { useState } from 'react';
import { api, downloadFile } from '../api.js';
import { Empty, LoadState, Notice, Panel, useAction, useLoad } from '../shared.jsx';

const kind = column => (column.sourceType === 'Quiz' ? 'Bài kiểm tra' : 'Bài tập');
const score = value =>
  value == null ? '—' : Number(value).toLocaleString('vi-VN', { maximumFractionDigits: 2 });

// Sinh viên xem mỗi mục một dòng: đọc được trên điện thoại, không phải kéo ngang như bảng của cả lớp.
function MyGrades({ columns, row }) {
  if (!row) return <Empty>Chưa có điểm.</Empty>;
  return (
    <div className="table-scroll section-gap">
      <table className="gradebook my-grades">
        <thead>
          <tr>
            <th>Mục</th>
            <th>Trọng số</th>
            <th>Điểm (thang 10)</th>
          </tr>
        </thead>
        <tbody>
          {columns.map((column, index) => (
            <tr key={`${column.sourceType}-${column.sourceId}`}>
              <td>
                {column.title}
                <small>{kind(column)}</small>
              </td>
              <td>{score(column.weight)}%</td>
              <td>{score(row.scores[index])}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th colSpan={2}>Điểm tổng</th>
            <td>
              <b>{score(row.total)}</b>
            </td>
          </tr>
        </tfoot>
      </table>
    </div>
  );
}

export function Gradebook({ courseId, token, role }) {
  const book = useLoad(
    signal => api(`/api/courses/${courseId}/gradebook`, { token, signal }),
    [courseId, token]
  );
  const [weights, setWeights] = useState(null);
  const action = useAction();
  const data = book.data;
  const weightTotal = weights
    ? Math.round(weights.reduce((sum, w) => sum + Number(w || 0), 0) * 100) / 100
    : 0;
  async function saveWeights(event) {
    event.preventDefault();
    await action.run(async () => {
      const items = data.columns.map((column, index) => ({
        sourceType: column.sourceType,
        sourceId: column.sourceId,
        weight: Number(weights[index]),
      }));
      if (weightTotal !== 100)
        throw new Error(`Tổng trọng số đang là ${score(weightTotal)}%, cần đúng 100%.`);
      await api(`/api/courses/${courseId}/gradebook/weights`, { token, method: 'PUT', body: { items } });
      setWeights(null);
      book.reload();
    }, 'Đã lưu trọng số và tính lại điểm tổng.');
  }
  return (
    <Panel
      title={role === 'Lecturer' ? 'Sổ điểm khóa học' : 'Điểm của tôi'}
      subtitle="Điểm từng Quiz (theo cách tính điểm của Quiz) và bài tập quy về thang 10; điểm tổng theo trọng số, cột chưa có điểm tính 0."
    >
      <Notice {...action} />
      <LoadState resource={book}>
        {data &&
          (data.columns.length ? (
            <>
              {role === 'Lecturer' && (
                <div className="actions">
                  <button
                    className="btn primary"
                    disabled={action.busy}
                    onClick={() =>
                      action.run(() =>
                        downloadFile(
                          `/api/courses/${courseId}/gradebook/export`,
                          token,
                          `so_diem_${data.courseCode}.xlsx`
                        )
                      )
                    }
                  >
                    Xuất Excel (.xlsx)
                  </button>
                  <button
                    className="btn outline"
                    onClick={() => setWeights(weights ? null : data.columns.map(column => column.weight))}
                  >
                    {weights ? 'Đóng trọng số' : 'Đặt trọng số'}
                  </button>
                </div>
              )}
              {weights && (
                <form onSubmit={saveWeights} className="section-gap">
                  <fieldset className="stack" disabled={action.busy}>
                    {data.columns.map((column, index) => (
                      <label className="weight-line" key={`${column.sourceType}-${column.sourceId}`}>
                        <input
                          type="number"
                          min={0}
                          max={100}
                          step={0.01}
                          className="weight-input"
                          value={weights[index]}
                          onChange={e =>
                            setWeights(weights.map((w, i) => (i === index ? e.target.value : w)))
                          }
                        />
                        <span>%</span>
                        <span>
                          {column.title} <small>{kind(column)}</small>
                        </span>
                      </label>
                    ))}
                    <small>Tổng hiện tại: {score(weightTotal)}%</small>
                    <button className="btn primary">Lưu trọng số</button>
                  </fieldset>
                </form>
              )}
              {role === 'Student' ? (
                <MyGrades columns={data.columns} row={data.rows[0]} />
              ) : (
                <div className="table-scroll section-gap">
                  <table className="gradebook">
                    <thead>
                      <tr>
                        <th>Sinh viên</th>
                        {data.columns.map(column => (
                          <th key={`${column.sourceType}-${column.sourceId}`}>
                            {column.title}
                            <small>
                              {kind(column)}, {score(column.weight)}%
                            </small>
                          </th>
                        ))}
                        <th>Tổng (thang 10)</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.rows.length ? (
                        data.rows.map(row => (
                          <tr key={row.studentId}>
                            <td>
                              <b>{row.studentName}</b>
                              <small>{row.username}</small>
                            </td>
                            {row.scores.map((value, index) => (
                              <td key={index}>{score(value)}</td>
                            ))}
                            <td>
                              <b>{score(row.total)}</b>
                            </td>
                          </tr>
                        ))
                      ) : (
                        <tr>
                          <td colSpan={data.columns.length + 2}>Chưa có sinh viên.</td>
                        </tr>
                      )}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          ) : (
            <Empty>Chưa có Quiz phát hành hoặc bài tập để tính điểm.</Empty>
          ))}
      </LoadState>
    </Panel>
  );
}
