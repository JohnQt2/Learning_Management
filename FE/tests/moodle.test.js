import test from 'node:test';
import assert from 'node:assert/strict';
import {
  answerPayload,
  changeQuestionType,
  emptyQuestion,
  fromLocalInput,
  parseUserRows,
  submissionAnswers,
  toLocalInput,
  validateQuestion,
} from '../src/utils.js';

test('câu nhiều đáp án và Đúng/Sai được kiểm tra trước khi gửi', () => {
  const multi = {
    ...changeQuestionType(emptyQuestion(), 'Multi'),
    content: 'Chọn?',
    options: ['A', 'B', 'C', 'D'],
  };
  assert.match(validateQuestion({ ...multi, correct: [0] }), /ít nhất 2/);
  assert.equal(validateQuestion({ ...multi, correct: [0, 2] }), '');
  assert.match(validateQuestion({ ...multi, correct: [0, 1, 2, 3] }), /ít nhất 1 đáp án sai/);
  const tf = { ...changeQuestionType(emptyQuestion(), 'TrueFalse'), content: 'Đúng không?' };
  assert.deepEqual(tf.options, ['Đúng', 'Sai']);
  assert.equal(validateQuestion({ ...tf, correct: 1 }), '');
});

test('bài làm gửi nhiều lựa chọn cho câu nhiều đáp án', () => {
  const quiz = {
    questions: [
      { id: 1, type: 'Single', options: [{ id: 11 }, { id: 12 }] },
      { id: 2, type: 'Multi', options: [{ id: 21 }, { id: 22 }, { id: 23 }] },
    ],
  };
  assert.deepEqual(submissionAnswers(quiz, { 1: 12, 2: [21, 23] }), [
    { questionId: 1, selectedOptionId: 12 },
    { questionId: 2, selectedOptionId: 21, selectedOptionIds: [21, 23] },
  ]);
  assert.throws(() => submissionAnswers(quiz, { 1: 12, 2: [] }), /tất cả/);
  assert.equal(answerPayload(quiz.questions[1], [99]), null);
});

test('đọc danh sách tài khoản dán từ Excel hoặc CSV', () => {
  const rows = parseUserRows(
    'username,fullName,email,role\nsv001, Nguyễn Văn A, a@huce.edu.vn, Student\ngv01\tTrần B\t\tGiảng viên\tMatkhau@1'
  );
  assert.equal(rows.length, 2);
  assert.deepEqual(rows[0], {
    username: 'sv001',
    fullName: 'Nguyễn Văn A',
    email: 'a@huce.edu.vn',
    role: 'Student',
    password: null,
  });
  assert.equal(rows[1].role, 'Lecturer');
  assert.equal(rows[1].password, 'Matkhau@1');
});

test('ô giờ địa phương đổi qua lại với giờ UTC của API', () => {
  const iso = fromLocalInput('2026-12-22T08:30');
  assert.equal(toLocalInput(iso), '2026-12-22T08:30');
  assert.equal(fromLocalInput(''), null);
});
