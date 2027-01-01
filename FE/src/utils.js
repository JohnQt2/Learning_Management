export const ROLES = { Lecturer: 'Giảng viên', Student: 'Sinh viên', Admin: 'Quản trị viên' };
// EF dates are stored in UTC; SQLite may return an ISO value without a zone.
export function apiTimestamp(value) {
  if (value == null || value === '') return NaN;
  const normalized =
    typeof value === 'string' && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?$/.test(value)
      ? `${value}Z`
      : value;
  return new Date(normalized).getTime();
}
export function formatTime(value) {
  const timestamp = apiTimestamp(value);
  return Number.isFinite(timestamp) ? new Date(timestamp).toLocaleString('vi-VN') : '—';
}
// Ngày giờ kiểu Moodle: "Thứ Ba, 29 tháng 12 2026, 23:59".
const WEEKDAYS = ['Chủ Nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
export function moodleDate(value) {
  const timestamp = apiTimestamp(value);
  if (!Number.isFinite(timestamp)) return '—';
  const d = new Date(timestamp);
  const pad = number => String(number).padStart(2, '0');
  return `${WEEKDAYS[d.getDay()]}, ${d.getDate()} tháng ${d.getMonth() + 1} ${d.getFullYear()}, ${pad(d.getHours())}:${pad(d.getMinutes())}`;
}
export const emptyQuestion = () => ({
  type: 'Single',
  content: '',
  explanation: '',
  difficulty: '',
  categoryId: '',
  options: ['', '', '', ''],
  correct: 0,
});
export const QUESTION_TYPES = { Single: 'Một đáp án', Multi: 'Nhiều đáp án', TrueFalse: 'Đúng/Sai' };
// Đổi loại câu: Đúng/Sai có sẵn 2 phương án; Nhiều đáp án dùng mảng chỉ số đúng.
export function changeQuestionType(form, type) {
  if (type === 'TrueFalse') return { ...form, type, options: ['Đúng', 'Sai'], correct: 0 };
  const options = form.type === 'TrueFalse' ? ['', '', '', ''] : form.options;
  if (type === 'Multi')
    return { ...form, type, options, correct: Array.isArray(form.correct) ? form.correct : [] };
  return {
    ...form,
    type,
    options,
    correct: Array.isArray(form.correct) ? (form.correct[0] ?? 0) : form.correct,
  };
}
export const DIFFICULTIES = { Easy: 'Dễ', Medium: 'Trung bình', Hard: 'Khó' };
export const formatScore = value =>
  value == null
    ? 'Chưa có bài nộp'
    : `${Number(value).toLocaleString('vi-VN', { maximumFractionDigits: 2 })}/10`;

export function filterQuestions(
  questions,
  { search = '', status = '', topicId = '', source = '', difficulty = '' } = {}
) {
  const term = search.trim().toLocaleLowerCase('vi-VN');
  return questions.filter(
    question =>
      (!status || question.status === status) &&
      (!topicId || String(question.topicId) === String(topicId)) &&
      (!source || question.source === source) &&
      (!difficulty ||
        (difficulty === 'Unspecified' ? !question.difficulty : question.difficulty === difficulty)) &&
      question.content.toLocaleLowerCase('vi-VN').includes(term)
  );
}

export function validateAccount({ username, fullName, password }) {
  if (!/^[a-z0-9_.-]{3,40}$/.test(username.trim().toLowerCase()))
    return 'Tên đăng nhập cần 3–40 ký tự: a–z, 0–9, dấu chấm, gạch dưới hoặc gạch ngang.';
  if (fullName.trim().length < 2 || fullName.trim().length > 100) return 'Họ tên cần 2–100 ký tự.';
  if (password.length < 8 || password.length > 128) return 'Mật khẩu cần 8–128 ký tự.';
  return '';
}

export function validateProfile({ fullName, email = '' }) {
  if (fullName.trim().length < 2 || fullName.trim().length > 100) return 'Họ tên cần 2–100 ký tự.';
  if (email.trim() && (email.trim().length > 254 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())))
    return 'Nhập địa chỉ email hợp lệ (tối đa 254 ký tự).';
  return '';
}

export function validateQuestion(question) {
  const type = question.type || 'Single';
  const count = question.options.length;
  if (!question.content.trim()) return 'Nhập nội dung câu hỏi.';
  if (question.options.some(option => !option.trim())) return 'Nhập đủ các phương án không rỗng.';
  if (type === 'Single' && count !== 4) return 'Nhập đủ 4 phương án không rỗng.';
  if (type === 'TrueFalse' && count !== 2) return 'Câu Đúng/Sai cần đúng 2 phương án.';
  if (type === 'Multi' && (count < 4 || count > 6)) return 'Câu nhiều đáp án cần 4–6 phương án.';
  if (type === 'Multi') {
    const picked = Array.isArray(question.correct) ? question.correct : [];
    if (picked.length < 2 || picked.length >= count)
      return 'Chọn ít nhất 2 đáp án đúng và để lại ít nhất 1 đáp án sai.';
  } else if (!Number.isInteger(question.correct) || question.correct < 0 || question.correct >= count)
    return 'Chọn đúng một đáp án.';
  if (new Set(question.options.map(option => option.trim().toLowerCase())).size !== count)
    return 'Các phương án cần khác nhau.';
  if (question.difficulty && !DIFFICULTIES[question.difficulty]) return 'Chọn độ khó hợp lệ.';
  return '';
}

export const MATERIAL_EXTENSIONS = ['.txt', '.pdf', '.docx', '.pptx', '.md'];
export function formatFileSize(value) {
  if (value == null || !Number.isFinite(Number(value))) return 'Chưa có dữ liệu dung lượng';
  const size = Number(value);
  if (size < 1000) return `${size.toLocaleString('vi-VN')} B`;
  return `${(size / (size < 1000000 ? 1000 : 1000000)).toLocaleString('vi-VN', { maximumFractionDigits: 2 })} ${size < 1000000 ? 'KB' : 'MB'}`;
}
export function validateUpload(file, maxBytes = 5000000, extensions = MATERIAL_EXTENSIONS) {
  if (!file) return 'Chọn tệp học liệu.';
  const extension = file.name.slice(file.name.lastIndexOf('.')).toLowerCase();
  if (!extensions.includes(extension)) return `Chỉ hỗ trợ ${extensions.join(', ')}.`;
  if (file.size === 0 || file.size > maxBytes)
    return `Tệp cần có nội dung và không vượt quá ${formatFileSize(maxBytes)}.`;
  return '';
}

export function sessionExpiry(session) {
  if (session?.expiresAtUtc) return apiTimestamp(session.expiresAtUtc) || 0;
  try {
    const tokenPart = session.accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const expires = JSON.parse(atob(tokenPart)).exp * 1000;
    return Number.isFinite(expires) ? expires : 0;
  } catch {
    return 0;
  }
}

// Câu nhiều đáp án lưu mảng id đã chọn; các loại khác lưu một id.
function answeredIds(question, value) {
  const ids = (Array.isArray(value) ? value : value == null || value === '' ? [] : [value]).map(Number);
  return ids.filter(id => question.options.some(option => option.id === id));
}
export function answerPayload(question, value) {
  const ids = answeredIds(question, value);
  if (!ids.length) return null;
  return question.type === 'Multi'
    ? { questionId: question.id, selectedOptionId: ids[0], selectedOptionIds: ids }
    : { questionId: question.id, selectedOptionId: ids[0] };
}
export function submissionAnswers(quiz, selected) {
  if (
    !quiz.questions.length ||
    quiz.questions.some(question => !answeredIds(question, selected[question.id]).length)
  ) {
    throw new Error('Bạn cần chọn một phương án cho tất cả câu hỏi trước khi nộp.');
  }
  return quiz.questions.map(question => answerPayload(question, selected[question.id]));
}

// Trạng thái hiển thị cho Quiz và câu hỏi.
export const QUIZ_STATUS = { Draft: 'Bản nháp', Published: 'Đang mở', Closed: 'Đã đóng' };
export const QUESTION_STATUS = { Draft: 'Bản nháp', Approved: 'Đã duyệt', Rejected: 'Đã loại' };

// Đường dẫn theo trang bằng hash, ví dụ #/courses/12/quizzes. Không cần thêm thư viện router;
// làm mới trang (F5) hoặc gửi link vẫn mở đúng màn hình.
export const VIEWS = ['home', 'dashboard', 'courses', 'history', 'recommendations', 'profile', 'admin'];
export const COURSE_TABS = [
  'content',
  'announcements',
  'assignments',
  'forum',
  'questions',
  'quizzes',
  'grades',
  'students',
  'statistics',
  'settings',
  'participants',
  'activity',
];
// Trang quản trị: #/admin/<mục>, VD #/admin/courses.
export const ADMIN_TABS = ['overview', 'users', 'courses', 'categories', 'audit', 'ai'];
export const ROLE_VIEWS = {
  Admin: ['admin', 'home', 'courses', 'profile'],
  Lecturer: ['dashboard', 'home', 'courses', 'profile'],
  Student: ['dashboard', 'home', 'courses', 'history', 'recommendations', 'profile'],
};
export function parseRoute(hash = '') {
  const parts = String(hash).replace(/^#\/?/, '').split('/').filter(Boolean);
  const view = VIEWS.includes(parts[0]) ? parts[0] : '';
  if (view === 'admin') return { view, courseId: '', tab: ADMIN_TABS.includes(parts[1]) ? parts[1] : '' };
  if (view !== 'courses') return { view, courseId: '', tab: '' };
  const courseId = /^\d{1,9}$/.test(parts[1] || '') ? parts[1] : '';
  const tab = courseId && COURSE_TABS.includes(parts[2]) ? parts[2] : '';
  if (tab === 'activity') {
    // Trang của một hoạt động: #/courses/12/activity/quiz-5
    const activity = /^[a-z]+(-[a-z]+)?(-\d{1,9})?$/.test(parts[3] || '') ? parts[3] : '';
    return activity ? { view, courseId, tab, activity } : { view, courseId, tab: '' };
  }
  return { view, courseId, tab };
}
export function buildRoute({ view, courseId = '', tab = '', activity = '' }) {
  if (!VIEWS.includes(view)) return '#/';
  if (view === 'admin') return ADMIN_TABS.includes(tab) && tab !== 'overview' ? `#/admin/${tab}` : '#/admin';
  if (view !== 'courses' || !courseId) return `#/${view}`;
  if (tab === 'activity')
    return activity ? `#/courses/${courseId}/activity/${activity}` : `#/courses/${courseId}`;
  return `#/courses/${courseId}${tab && tab !== 'content' ? `/${tab}` : ''}`;
}
export function routeForRole(route, role) {
  const allowed = ROLE_VIEWS[role] || [];
  return allowed.includes(route.view) ? route : { view: allowed[0] || '', courseId: '', tab: '' };
}

// Ô nhập datetime-local dùng giờ máy người dùng; API nhận và trả giờ UTC.
export function toLocalInput(value) {
  const timestamp = apiTimestamp(value);
  if (!Number.isFinite(timestamp)) return '';
  const date = new Date(timestamp);
  const pad = number => String(number).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}
export function fromLocalInput(value) {
  if (!value) return null;
  const date = new Date(value);
  return Number.isFinite(date.getTime()) ? date.toISOString() : null;
}
export function formatBytes(bytes) {
  if (!Number.isFinite(bytes)) return '';
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1_000_000) return `${Math.round(bytes / 1024)} KB`;
  return `${(bytes / 1_000_000).toFixed(1)} MB`;
}
// Thời gian còn lại dạng mm:ss hoặc h:mm:ss cho đồng hồ làm Quiz.
export function formatCountdown(milliseconds) {
  const total = Math.max(0, Math.floor(milliseconds / 1000));
  const hours = Math.floor(total / 3600);
  const minutes = Math.floor((total % 3600) / 60);
  const seconds = total % 60;
  const pad = number => String(number).padStart(2, '0');
  return hours ? `${hours}:${pad(minutes)}:${pad(seconds)}` : `${pad(minutes)}:${pad(seconds)}`;
}
export const SUBMISSION_STATUS = { Submitted: 'Đã nộp', Late: 'Nộp muộn' };
export const GRADING_METHODS = { Highest: 'Điểm cao nhất', Last: 'Lượt cuối cùng' };
export const NOTIFICATION_TABS = {
  Announcement: 'announcements',
  Assignment: 'assignments',
  Graded: 'assignments',
  Quiz: 'quizzes',
  ForumReply: 'forum',
};
export const AI_FEATURES = {
  Questions: 'AI sinh câu hỏi từ học liệu',
  Summary: 'AI tóm tắt học liệu cho sinh viên',
  Explain: 'AI giải thích câu làm sai sau khi nộp Quiz',
  Feedback: 'AI gợi ý nhận xét bài tập cho giảng viên',
};
// Đọc danh sách tài khoản dán từ Excel/CSV: username, họ tên, email, vai trò (Student/Lecturer), mật khẩu (tùy chọn).
export function parseUserRows(text) {
  return text
    .split(/\r?\n/)
    .map(line => line.trim())
    .filter(Boolean)
    .map(line => line.split(/\t|,|;/).map(cell => cell.trim()))
    .filter(cells => !/^username$/i.test(cells[0]))
    .map(([username = '', fullName = '', email = '', role = 'Student', password = '']) => ({
      username,
      fullName,
      email: email || null,
      role: /^(lecturer|giảng viên|gv)$/i.test(role) ? 'Lecturer' : 'Student',
      password: password || null,
    }));
}

// ---------- Trang quản trị
export const AUDIT_LABELS = {
  'Login.Success': 'Đăng nhập thành công',
  'Login.Failed': 'Đăng nhập thất bại',
  'Password.Changed': 'Đổi mật khẩu',
  'User.Create': 'Tạo tài khoản',
  'User.Import': 'Nhập danh sách tài khoản',
  'User.Update': 'Sửa tài khoản',
  'User.Lock': 'Khóa tài khoản',
  'User.Unlock': 'Mở khóa tài khoản',
  'User.ResetPassword': 'Đặt lại mật khẩu',
  'Course.Create': 'Tạo khóa học',
  'Course.Update': 'Sửa khóa học',
  'Course.AssignLecturer': 'Đổi giảng viên phụ trách',
  'Course.Hide': 'Ẩn khóa học',
  'Course.Show': 'Hiện khóa học',
  'Course.Delete': 'Xóa khóa học',
  'Course.Restore': 'Khôi phục khóa học',
  'Enrollment.Add': 'Ghi danh',
  'Enrollment.Remove': 'Gỡ ghi danh',
  'Category.Create': 'Tạo nhóm chuyên môn',
  'Category.Update': 'Sửa nhóm chuyên môn',
  'Category.Delete': 'Xóa nhóm chuyên môn',
};
export const AUDIT_GROUPS = [
  ['Login', 'Đăng nhập'],
  ['Password', 'Mật khẩu'],
  ['User', 'Tài khoản'],
  ['Course', 'Khóa học'],
  ['Enrollment', 'Ghi danh'],
  ['Category', 'Nhóm chuyên môn'],
];

// Gom kết quả thao tác hàng loạt thành một câu cho thông báo.
export function bulkSummary(rows) {
  const done = rows.filter(row => row.status === 'Done').length;
  const skipped = rows.length - done;
  return skipped ? `Đã xử lý ${done} tài khoản, bỏ qua ${skipped}.` : `Đã xử lý ${done} tài khoản.`;
}

// Ô bắt đầu bằng = + - @ được thêm dấu nháy đơn để Excel không chạy nội dung người dùng nhập như công thức.
export function csvLine(values) {
  return values
    .map(value => {
      const text = String(value ?? '');
      return `"${(/^[=+\-@\t\r]/.test(text) ? "'" + text : text).replace(/"/g, '""')}"`;
    })
    .join(',');
}

export function auditQuery({ actor, action, from, to }, page, pageSize = 50) {
  const q = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
  if (actor.trim()) q.set('actor', actor.trim());
  if (action) q.set('action', action);
  if (from) q.set('from', from);
  if (to) q.set('to', to);
  return q;
}
