import React from 'react';
import { api } from '../api.js';
import { Field, useLoad } from '../shared.jsx';

// Nhóm chuyên môn: chọn trong danh mục do quản trị viên khai báo. Khi danh mục còn trống (hệ thống mới),
// vẫn cho gõ tự do như trước để giảng viên không bị chặn tạo khóa học.
export function CategoryField({ token, value, onChange, label = 'Nhóm chuyên môn' }) {
  const list = useLoad(signal => api('/api/course-categories', { token, signal }), [token]);
  const items = list.data || [];
  if (list.loading && !list.data)
    return (
      <Field label={label}>
        <select disabled>
          <option>Đang tải danh mục…</option>
        </select>
      </Field>
    );
  if (!items.length)
    return (
      <Field label={label}>
        <input
          maxLength={150}
          placeholder="VD: Nhóm chuyên môn Khoa học máy tính"
          value={value}
          onChange={event => onChange(event.target.value)}
        />
      </Field>
    );
  const known = !value || items.some(item => item.name === value);
  return (
    <Field label={label}>
      <select value={value} onChange={event => onChange(event.target.value)}>
        <option value="">Chưa phân nhóm</option>
        {items.map(item => (
          <option key={item.id} value={item.name}>
            {item.name}
          </option>
        ))}
        {!known && <option value={value}>{value} (ngoài danh mục)</option>}
      </select>
    </Field>
  );
}
