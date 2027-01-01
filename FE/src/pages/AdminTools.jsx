import React, { useState } from 'react';
import { api } from '../api.js';
import { Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import { AI_FEATURES, csvLine, parseUserRows } from '../utils.js';

// Tài khoản do quản trị viên cấp: tạo từng người hoặc nhập danh sách; mật khẩu tạm chỉ hiện một lần.
export function AdminAccounts({ token, onChange }) {
  const [form, setForm] = useState({ username: '', fullName: '', email: '', role: 'Student', password: '' });
  // Bắt đổi mật khẩu ở lần đăng nhập sau: luôn bật khi hệ thống sinh mật khẩu tạm; với mật khẩu tự đặt thì tùy chọn.
  const [mustChange, setMustChange] = useState(true);
  const [created, setCreated] = useState(null);
  const [text, setText] = useState('');
  const [rows, setRows] = useState(null);
  const action = useAction();
  async function create(event) {
    event.preventDefault();
    await action.run(async () => {
      const data = await api('/api/admin/users', {
        token,
        method: 'POST',
        body: {
          ...form,
          email: form.email || null,
          password: form.password || null,
          mustChangePassword: form.password ? mustChange : true,
        },
      });
      setCreated(data);
      setForm({ username: '', fullName: '', email: '', role: form.role, password: '' });
      onChange?.();
    }, 'Đã tạo tài khoản.');
  }
  async function importRows(event) {
    event.preventDefault();
    await action.run(async () => {
      const users = parseUserRows(text);
      if (!users.length) throw new Error('Chưa có dòng nào hợp lệ.');
      setRows(
        await api('/api/admin/users/import', {
          token,
          method: 'POST',
          body: { users: users.map(u => ({ ...u, mustChangePassword: u.password ? mustChange : true })) },
        })
      );
      onChange?.();
    });
  }
  function downloadCsv() {
    const lines = ['username,fullName,status,temporaryPassword,message'].concat(
      rows.map(r => csvLine([r.username, '', r.status, r.temporaryPassword || '', r.message]))
    );
    const blob = new Blob(['\ufeff' + lines.join('\n')], { type: 'text/csv;charset=utf-8' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = 'tai_khoan_moi.csv';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }
  return (
    <>
      <Panel
        title="Cấp tài khoản"
        subtitle="Hệ thống không cho tự đăng ký: quản trị viên tạo tài khoản sinh viên và giảng viên."
      >
        <Notice {...action} />
        <form onSubmit={create}>
          <fieldset className="formgrid" disabled={action.busy}>
            <Field label="Username">
              <input
                required
                minLength={3}
                maxLength={40}
                value={form.username}
                onChange={e => setForm({ ...form, username: e.target.value })}
              />
            </Field>
            <Field label="Họ tên">
              <input
                required
                minLength={2}
                maxLength={100}
                value={form.fullName}
                onChange={e => setForm({ ...form, fullName: e.target.value })}
              />
            </Field>
            <Field label="Email">
              <input
                type="email"
                maxLength={254}
                value={form.email}
                onChange={e => setForm({ ...form, email: e.target.value })}
              />
            </Field>
            <Field label="Vai trò">
              <select value={form.role} onChange={e => setForm({ ...form, role: e.target.value })}>
                <option value="Student">Sinh viên</option>
                <option value="Lecturer">Giảng viên</option>
              </select>
            </Field>
            <Field label="Mật khẩu (để trống = sinh mật khẩu tạm)">
              <input
                type="password"
                autoComplete="new-password"
                minLength={8}
                maxLength={128}
                value={form.password}
                onChange={e => setForm({ ...form, password: e.target.value })}
              />
            </Field>
            <label className="check-line">
              <input
                type="checkbox"
                checked={mustChange || !form.password}
                disabled={!form.password}
                onChange={e => setMustChange(e.target.checked)}
              />
              Bắt đổi mật khẩu ở lần đăng nhập đầu
              {!form.password && <small className="muted"> (luôn bật với mật khẩu tạm)</small>}
            </label>
            <button className="btn primary">Tạo tài khoản</button>
          </fieldset>
        </form>
        {created && (
          <div className="ai-box">
            <b>
              {created.user.username} – {created.user.fullName}
            </b>
            {created.temporaryPassword ? (
              <p>
                Mật khẩu tạm (chỉ hiện một lần): <code>{created.temporaryPassword}</code>
              </p>
            ) : (
              <p>Đã đặt mật khẩu theo giá trị bạn nhập.</p>
            )}
          </div>
        )}
      </Panel>
      <Panel
        title="Nhập danh sách tài khoản"
        subtitle="Mỗi dòng: username, họ tên, email, vai trò (Student/Lecturer), mật khẩu (tùy chọn). Có thể dán từ Excel."
      >
        <form onSubmit={importRows}>
          <fieldset className="stack" disabled={action.busy}>
            <textarea
              rows={5}
              required
              value={text}
              onChange={e => setText(e.target.value)}
              placeholder={
                'sv001, Nguyễn Văn A, sv001@huce.edu.vn, Student\ngv01, Trần Văn B, gv01@huce.edu.vn, Lecturer'
              }
            />
            <label className="check-line">
              <input type="checkbox" checked={mustChange} onChange={e => setMustChange(e.target.checked)} />
              Dòng có mật khẩu tự đặt cũng phải đổi ở lần đăng nhập đầu (dòng để trống mật khẩu luôn phải đổi)
            </label>
            <button className="btn primary">Nhập danh sách</button>
          </fieldset>
        </form>
        {rows && (
          <>
            <div className="actions section-gap">
              <button className="btn outline" onClick={downloadCsv}>
                Tải kết quả (CSV, có mật khẩu tạm)
              </button>
            </div>
            <div className="itemlist">
              {rows.map(row => (
                <div className="item" key={row.row}>
                  <div>
                    <b>
                      Dòng {row.row}: {row.username || '(trống)'}
                    </b>
                    <small>
                      {row.message}
                      {row.temporaryPassword && ` · mật khẩu tạm: ${row.temporaryPassword}`}
                    </small>
                  </div>
                  <Tag ok={row.status === 'Created'}>
                    {row.status === 'Created' ? 'Đã tạo' : row.status === 'Exists' ? 'Đã tồn tại' : 'Lỗi'}
                  </Tag>
                </div>
              ))}
            </div>
          </>
        )}
      </Panel>
    </>
  );
}

// Báo cáo lượt gọi AI 30 ngày gần nhất (FR37).
export function AiUsage({ token }) {
  const usage = useLoad(signal => api('/api/admin/ai-usage?days=30', { token, signal }), [token]);
  return (
    <Panel title="Lượt gọi AI (30 ngày)" subtitle="Đếm theo tính năng; không lưu nội dung gửi cho AI.">
      <LoadState resource={usage}>
        {usage.data && (
          <>
            {!usage.data.aiConfigured && <p className="muted">Máy chủ đang tắt AI.</p>}
            <div className="table-scroll">
              <table className="gradebook">
                <thead>
                  <tr>
                    <th>Tính năng</th>
                    <th>Tổng</th>
                    <th>Thành công</th>
                    <th>Lỗi</th>
                    <th>Lượt gọi dịch vụ AI</th>
                  </tr>
                </thead>
                <tbody>
                  {usage.data.features.map(row => (
                    <tr key={row.feature}>
                      <td>{AI_FEATURES[row.feature] || row.feature}</td>
                      <td>{row.total}</td>
                      <td>{row.success}</td>
                      <td>{row.failed}</td>
                      <td>{row.providerRequests}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </LoadState>
    </Panel>
  );
}
