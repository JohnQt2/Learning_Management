import test from 'node:test';
import assert from 'node:assert/strict';
import { coursePattern, courseInk, initials, sinceText, splitName, viInitial } from '../src/ui/pattern.js';

test('chữ cái đầu theo bảng chữ cái tiếng Việt', () => {
  assert.equal(viInitial('Ánh'), 'A');
  assert.equal(viInitial('Ấn'), 'Â');
  assert.equal(viInitial('Ăn'), 'Ă');
  assert.equal(viInitial('Đức'), 'Đ');
  assert.equal(viInitial('Ơn'), 'Ơ');
  assert.equal(viInitial('Ứng'), 'Ư');
  assert.equal(viInitial('ê'), 'Ê');
  assert.equal(viInitial(''), '');
});

test('tách họ, tên đệm và tên; viết tắt ảnh đại diện', () => {
  assert.deepEqual(splitName('Nguyễn Đình Anh'), { family: 'Nguyễn', given: 'Đình Anh', last: 'Anh' });
  assert.deepEqual(splitName('Hải'), { family: 'Hải', given: '', last: 'Hải' });
  assert.equal(initials('Nguyễn Đình Anh'), 'NA');
  assert.equal(initials(''), '?');
});

test('khoảng thời gian kể từ lần vào lớp', () => {
  const now = Date.parse('2026-12-22T12:00:00Z');
  assert.equal(sinceText(null, now), 'Chưa bao giờ');
  assert.equal(sinceText('2026-12-22T11:59:30Z', now), 'Vừa xong');
  assert.equal(sinceText('2026-12-22T09:30:00', now), '2 giờ 30 phút');
  assert.equal(sinceText('2026-12-03T19:00:00Z', now), '18 ngày 17 giờ');
});

test('bìa khóa học cố định theo mã khóa học', () => {
  assert.equal(coursePattern('DEMO-MOODLE'), coursePattern('DEMO-MOODLE'));
  assert.match(coursePattern('68CS1'), /^url\("data:image\/svg\+xml,/);
  assert.equal(courseInk('68CS1'), courseInk('68CS1'));
});
