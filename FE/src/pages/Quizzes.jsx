import React, { useEffect, useRef, useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import {
  answerPayload,
  apiTimestamp,
  formatCountdown,
  formatTime,
  fromLocalInput,
  GRADING_METHODS,
  QUIZ_STATUS,
  submissionAnswers,
  toLocalInput,
} from '../utils.js';
import { ResultDetail } from './Results.jsx';
import { QuizStatistics } from './QuizStatistics.jsx';

export function LecturerQuizzes({
  courseId,
  token,
  quizzes,
  questions,
  onChange,
  topics = [],
  defaultTopicId = '',
  single = false,
  createOnly = false,
}) {
  const blank = () => ({ title: '', description: '', topicId: defaultTopicId ? String(defaultTopicId) : '' });
  const [create, setCreate] = useState(blank),
    [selectedId, setSelectedId] = useState(single && quizzes[0] ? quizzes[0].id : null),
    [statsId, setStatsId] = useState(null);
  const action = useAction();
  async function add(event) {
    event.preventDefault();
    await action.run(async () => {
      if (!create.title.trim()) throw new Error('Nhập tên bài kiểm tra.');
      const data = await api('/api/quizzes', {
        token,
        method: 'POST',
        body: {
          courseId,
          title: create.title,
          description: create.description,
          topicId: create.topicId ? Number(create.topicId) : null,
        },
      });
      setCreate(blank());
      setSelectedId(data.id);
      onChange();
    }, 'Đã tạo bài kiểm tra nháp. Chọn câu hỏi đã duyệt và lưu trước khi phát hành.');
  }
  async function moveTopic(quiz, topicId) {
    await action.run(async () => {
      await api(`/api/quizzes/${quiz.id}/topic`, {
        token,
        method: 'PUT',
        body: { topicId: topicId ? Number(topicId) : null },
      });
      onChange();
    }, 'Đã chuyển Quiz sang chủ đề mới.');
  }
  const topicName = id => topics.find(topic => topic.id === id)?.name || 'Chung';
  return (
    <>
      <Panel
        title={
          single
            ? quizzes[0]?.title || 'Bài kiểm tra'
            : createOnly
              ? 'Thêm đề kiểm tra (Quiz)'
              : 'Quản lý bài kiểm tra'
        }
        subtitle={
          single
            ? 'Soạn câu hỏi, cấu hình thời gian và lượt làm, phát hành và xem thống kê.'
            : 'Soạn bản nháp, chọn các câu hỏi đã duyệt, kiểm tra nội dung rồi phát hành.'
        }
      >
        <Notice {...action} />
        {!single && (
          <form onSubmit={add}>
            <fieldset className="stack" disabled={action.busy}>
              {topics.length > 0 && (
                <Field label="Chủ đề">
                  <select
                    value={create.topicId}
                    onChange={event => setCreate({ ...create, topicId: event.target.value })}
                  >
                    <option value="">Chung</option>
                    {topics.map(topic => (
                      <option key={topic.id} value={topic.id}>
                        {topic.name}
                      </option>
                    ))}
                  </select>
                </Field>
              )}
              <Field label="Tên bài kiểm tra">
                <input
                  required
                  maxLength={150}
                  value={create.title}
                  onChange={event => setCreate({ ...create, title: event.target.value })}
                />
              </Field>
              <Field label="Mô tả">
                <textarea
                  maxLength={2000}
                  rows={2}
                  value={create.description}
                  onChange={event => setCreate({ ...create, description: event.target.value })}
                />
              </Field>
              <button className="btn primary">Tạo bài kiểm tra nháp</button>
            </fieldset>
          </form>
        )}
        {!createOnly && (
          <div className="itemlist section-gap">
            {quizzes.length ? (
              quizzes.map(quiz => (
                <div className="item" key={quiz.id}>
                  <div>
                    <b>{quiz.title}</b>
                    <small>
                      #{quiz.id} · {quiz.questionCount ?? 0} câu hỏi ·{' '}
                      {quiz.status === 'Draft' ? 'Chưa phát hành' : formatTime(quiz.publishedAt)}
                    </small>
                    <small>{settingsSummary(quiz.settings)}</small>
                    {topics.length > 0 && (
                      <label className="inline-select">
                        Chủ đề:{' '}
                        <select
                          value={quiz.topicId || ''}
                          disabled={action.busy}
                          onChange={event => moveTopic(quiz, event.target.value)}
                          aria-label={`Chủ đề của ${quiz.title}`}
                        >
                          <option value="">Chung</option>
                          {topics.map(topic => (
                            <option key={topic.id} value={topic.id}>
                              {topic.name}
                            </option>
                          ))}
                        </select>
                      </label>
                    )}
                    {topics.length === 0 && quiz.topicId && <small>Chủ đề: {topicName(quiz.topicId)}</small>}
                  </div>
                  <Tag ok={quiz.status === 'Published'}>{QUIZ_STATUS[quiz.status] || quiz.status}</Tag>
                  <button
                    className="btn outline"
                    disabled={action.busy}
                    onClick={() => setSelectedId(quiz.id)}
                  >
                    {quiz.status === 'Draft' ? 'Soạn Quiz' : 'Xem câu hỏi'}
                  </button>
                  {quiz.status !== 'Draft' && (
                    <button className="btn outline" onClick={() => setStatsId(quiz.id)}>
                      Thống kê
                    </button>
                  )}
                </div>
              ))
            ) : (
              <Empty>Chưa có bài kiểm tra.</Empty>
            )}
          </div>
        )}
      </Panel>
      {statsId && (
        <QuizStatistics key={statsId} quizId={statsId} token={token} close={() => setStatsId(null)} />
      )}
      {selectedId && (
        <QuizEditor
          key={selectedId}
          id={selectedId}
          token={token}
          questions={questions}
          onChange={onChange}
          close={() => setSelectedId(null)}
        />
      )}
    </>
  );
}

export function settingsSummary(settings) {
  if (!settings) return '';
  const parts = [
    settings.timeLimitMinutes ? `${settings.timeLimitMinutes} phút` : 'không giới hạn thời gian',
    `${settings.maxAttempts} lượt (${GRADING_METHODS[settings.gradingMethod] || settings.gradingMethod})`,
  ];
  if (settings.openAt) parts.push(`mở ${formatTime(settings.openAt)}`);
  if (settings.closeAt) parts.push(`đóng ${formatTime(settings.closeAt)}`);
  if (settings.passGrade != null) parts.push(`điểm đạt ${settings.passGrade}`);
  return parts.join(' · ');
}

const settingsForm = settings => ({
  openAt: toLocalInput(settings?.openAt),
  closeAt: toLocalInput(settings?.closeAt),
  timeLimitMinutes: settings?.timeLimitMinutes ?? '',
  maxAttempts: settings?.maxAttempts ?? 1,
  gradingMethod: settings?.gradingMethod || 'Highest',
  passGrade: settings?.passGrade ?? '',
  shuffleQuestions: !!settings?.shuffleQuestions,
  shuffleOptions: !!settings?.shuffleOptions,
  reviewShowDetails: settings?.reviewShowDetails ?? true,
  reviewShowAnswers: settings?.reviewShowAnswers ?? true,
});

// Cấu hình Quiz theo Moodle: thời gian, số lượt, cách tính điểm, điểm đạt, trộn câu, tùy chọn xem lại.
function QuizSettingsForm({ quiz, token, onChange }) {
  const [form, setForm] = useState(() => settingsForm(quiz.settings));
  const action = useAction();
  const set = patch => setForm(previous => ({ ...previous, ...patch }));
  async function save(event) {
    event.preventDefault();
    await action.run(async () => {
      const settings = {
        openAt: fromLocalInput(form.openAt),
        closeAt: fromLocalInput(form.closeAt),
        timeLimitMinutes: form.timeLimitMinutes === '' ? null : Number(form.timeLimitMinutes),
        maxAttempts: Number(form.maxAttempts),
        gradingMethod: form.gradingMethod,
        passGrade: form.passGrade === '' ? null : Number(form.passGrade),
        shuffleQuestions: form.shuffleQuestions,
        shuffleOptions: form.shuffleOptions,
        reviewShowDetails: form.reviewShowDetails,
        reviewShowAnswers: form.reviewShowDetails && form.reviewShowAnswers,
      };
      await api(`/api/quizzes/${quiz.id}/settings`, {
        token,
        method: 'PUT',
        body: { settings, expectedRevision: quiz.revision },
      });
      onChange();
    }, 'Đã lưu cấu hình bài kiểm tra.');
  }
  return (
    <form onSubmit={save} className="section-gap settings-box">
      <h3>Cấu hình làm bài</h3>
      <Notice {...action} />
      <fieldset className="formgrid" disabled={action.busy}>
        <Field label="Mở bài từ (để trống = mở ngay khi phát hành)">
          <input type="datetime-local" value={form.openAt} onChange={e => set({ openAt: e.target.value })} />
        </Field>
        <Field label="Đóng bài lúc (để trống = mở đến khi giảng viên đóng)">
          <input
            type="datetime-local"
            value={form.closeAt}
            onChange={e => set({ closeAt: e.target.value })}
          />
        </Field>
        <Field label="Giới hạn thời gian (phút, để trống = không giới hạn)">
          <input
            type="number"
            min={1}
            max={600}
            value={form.timeLimitMinutes}
            onChange={e => set({ timeLimitMinutes: e.target.value })}
          />
        </Field>
        <Field label="Số lượt làm">
          <input
            type="number"
            min={1}
            max={10}
            value={form.maxAttempts}
            onChange={e => set({ maxAttempts: e.target.value })}
          />
        </Field>
        <Field label="Cách tính điểm khi làm nhiều lượt">
          <select value={form.gradingMethod} onChange={e => set({ gradingMethod: e.target.value })}>
            {Object.entries(GRADING_METHODS).map(([key, text]) => (
              <option key={key} value={key}>
                {text}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Điểm đạt (thang 10, để trống = không đặt)">
          <input
            type="number"
            min={0}
            max={10}
            step={0.25}
            value={form.passGrade}
            onChange={e => set({ passGrade: e.target.value })}
          />
        </Field>
        <label className="checkboxline">
          <input
            type="checkbox"
            checked={form.shuffleQuestions}
            onChange={e => set({ shuffleQuestions: e.target.checked })}
          />
          <span>Trộn thứ tự câu hỏi</span>
        </label>
        <label className="checkboxline">
          <input
            type="checkbox"
            checked={form.shuffleOptions}
            onChange={e => set({ shuffleOptions: e.target.checked })}
          />
          <span>Trộn thứ tự đáp án</span>
        </label>
        <label className="checkboxline">
          <input
            type="checkbox"
            checked={form.reviewShowDetails}
            onChange={e => set({ reviewShowDetails: e.target.checked })}
          />
          <span>Sau khi nộp, sinh viên xem đúng/sai từng câu</span>
        </label>
        <label className="checkboxline">
          <input
            type="checkbox"
            disabled={!form.reviewShowDetails}
            checked={form.reviewShowDetails && form.reviewShowAnswers}
            onChange={e => set({ reviewShowAnswers: e.target.checked })}
          />
          <span>Sau khi nộp, sinh viên xem đáp án đúng và giải thích</span>
        </label>
        <button className="btn outline">Lưu cấu hình</button>
      </fieldset>
    </form>
  );
}

function QuizEditor({ id, token, questions, onChange, close }) {
  const quiz = useLoad(signal => api(`/api/quizzes/${id}/authoring`, { token, signal }), [id, token]);
  return (
    <Panel title="Nội dung bài kiểm tra">
      <button className="btn outline" onClick={close}>
        Thu gọn
      </button>
      <LoadState resource={quiz}>
        {quiz.data && (
          <AuthoringForm
            key={quiz.data.id}
            quiz={quiz.data}
            token={token}
            questions={questions}
            onChange={() => {
              quiz.reload();
              onChange();
            }}
          />
        )}
      </LoadState>
    </Panel>
  );
}

function AuthoringForm({ quiz, token, questions, onChange }) {
  const [form, setForm] = useState({
    title: quiz.title,
    description: quiz.description || '',
    questionIds: quiz.questionIds || quiz.questions?.map(question => question.id) || [],
  });
  const action = useAction();
  const approved = questions.filter(question => question.status === 'Approved');
  async function closeQuiz() {
    if (!window.confirm('Đóng bài kiểm tra? Sinh viên chưa nộp sẽ không làm được nữa; điểm đã có vẫn giữ.'))
      return;
    await action.run(async () => {
      await api(`/api/quizzes/${quiz.id}/close`, { token, method: 'POST' });
      onChange();
    }, 'Đã đóng bài kiểm tra.');
  }
  async function submit(event) {
    event.preventDefault();
    const publish = event.nativeEvent.submitter?.value === 'publish';
    await action.run(
      async () => {
        if (!form.title.trim()) throw new Error('Nhập tên bài kiểm tra.');
        if (form.questionIds.length > 200) throw new Error('Mỗi bài kiểm tra được chọn tối đa 200 câu hỏi.');
        if (publish && !form.questionIds.length)
          throw new Error('Chọn ít nhất một câu hỏi trước khi phát hành.');
        // Gửi Revision đã tải về: nếu cửa sổ khác vừa lưu, máy chủ trả 409 thay vì ghi đè âm thầm.
        const saved = await api(`/api/quizzes/${quiz.id}`, {
          token,
          method: 'PUT',
          body: { ...form, expectedRevision: quiz.revision },
        });
        if (publish)
          await api(`/api/quizzes/${quiz.id}/publish`, {
            token,
            method: 'POST',
            body: { questionIds: form.questionIds, expectedRevision: saved.revision },
          });
        onChange();
      },
      publish
        ? 'Đã phát hành Quiz. Sinh viên trong khóa học có thể làm bài.'
        : 'Đã lưu bản nháp và danh sách câu hỏi.'
    );
  }
  return (
    <div className="section-gap">
      <Notice {...action} />
      {quiz.status === 'Draft' ? (
        <form onSubmit={submit}>
          <fieldset className="stack" disabled={action.busy}>
            <Field label="Tên Quiz">
              <input
                required
                maxLength={150}
                value={form.title}
                onChange={event => setForm({ ...form, title: event.target.value })}
              />
            </Field>
            <Field label="Mô tả">
              <textarea
                rows={2}
                maxLength={2000}
                value={form.description}
                onChange={event => setForm({ ...form, description: event.target.value })}
              />
            </Field>
            <h3>Chọn câu hỏi đã duyệt ({form.questionIds.length} đã chọn)</h3>
            {approved.length ? (
              approved.map(question => (
                <label key={question.id} className="checkboxline">
                  <input
                    type="checkbox"
                    checked={form.questionIds.includes(question.id)}
                    onChange={event =>
                      setForm({
                        ...form,
                        questionIds: event.target.checked
                          ? [...form.questionIds, question.id]
                          : form.questionIds.filter(id => id !== question.id),
                      })
                    }
                  />
                  <span>
                    #{question.id} · {question.content}
                  </span>
                </label>
              ))
            ) : (
              <Empty>Duyệt câu hỏi ở Ngân hàng câu hỏi trước khi phát hành Quiz.</Empty>
            )}
            <div className="actions">
              <button className="btn outline" type="submit" value="save">
                Lưu bản nháp
              </button>
              <button
                className="btn primary"
                type="submit"
                value="publish"
                disabled={!form.questionIds.length}
              >
                Phát hành Quiz
              </button>
            </div>
          </fieldset>
        </form>
      ) : (
        <>
          <h3>{quiz.title}</h3>
          <p>{quiz.description}</p>
          <div className="actions">
            <Tag ok={quiz.status === 'Published'}>{QUIZ_STATUS[quiz.status] || quiz.status}</Tag>
            {quiz.status === 'Published' && (
              <button className="btn outline" disabled={action.busy} onClick={closeQuiz}>
                Kết thúc nhận bài
              </button>
            )}
          </div>
        </>
      )}
      {quiz.status !== 'Closed' && <QuizSettingsForm quiz={quiz} token={token} onChange={onChange} />}
      <h3>{quiz.status === 'Draft' ? 'Câu hỏi đang chọn' : 'Câu hỏi trong bài kiểm tra'}</h3>
      {(quiz.status === 'Draft'
        ? approved.filter(question => form.questionIds.includes(question.id))
        : quiz.questions || []
      ).map((question, index) => (
        <article className="question-item" key={question.id}>
          <b>
            {index + 1}. {question.content}
          </b>
          <ol type="A">
            {question.options.map(option => (
              <li className={option.isCorrect ? 'correct' : ''} key={option.id}>
                {option.content}
                {option.isCorrect && ' ✓'}
              </li>
            ))}
          </ol>
          {question.explanation && <p className="explanation">{question.explanation}</p>}
        </article>
      ))}
    </div>
  );
}

export function StudentQuizzes({ token, quizzes }) {
  const attempts = useLoad(signal => api('/api/students/me/attempts', { token, signal }), [token]);
  const [taking, setTaking] = useState(null),
    [answers, setAnswers] = useState({}),
    [resultId, setResultId] = useState(null);
  const action = useAction();
  async function open(quizId) {
    await action.run(async () => {
      const quiz = await api(`/api/quizzes/${quizId}`, { token });
      setTaking({ ...quiz, clockOffset: apiTimestamp(quiz.info?.serverTime) - Date.now() || 0 });
      setAnswers({});
      setResultId(null);
    });
  }
  async function start() {
    await action.run(async () => {
      const quiz = await api(`/api/quizzes/${taking.id}/start`, { token, method: 'POST' });
      setTaking({ ...quiz, clockOffset: apiTimestamp(quiz.info?.serverTime) - Date.now() || 0 });
    }, 'Đã bắt đầu làm bài. Đồng hồ tính theo giờ máy chủ.');
  }
  async function submit(event, automatic = false) {
    event?.preventDefault();
    await action.run(
      async () => {
        // Quiz có giới hạn thời gian cho nộp thiếu (câu bỏ trống tính sai); Quiz thường phải trả lời đủ.
        const payload = taking.info?.attemptId
          ? taking.questions.map(question => answerPayload(question, answers[question.id])).filter(Boolean)
          : submissionAnswers(taking, answers);
        if (taking.info?.attemptId && !automatic && payload.length < taking.questions.length) {
          if (
            !window.confirm(
              `Còn ${taking.questions.length - payload.length} câu chưa trả lời (tính sai). Vẫn nộp?`
            )
          )
            throw new Error('Chưa nộp bài.');
        }
        const data = await api(`/api/quizzes/${taking.id}/submit`, {
          token,
          method: 'POST',
          body: { answers: payload },
        });
        setTaking(null);
        setAnswers({});
        setResultId(data.attemptId);
        attempts.reload();
        return data;
      },
      data =>
        `${automatic ? 'Hết giờ, bài đã được tự động nộp. ' : 'Nộp bài thành công. '}Lượt ${data.attemptNo}: ${data.score}/10` +
        (data.passed == null ? '.' : data.passed ? ' (đạt).' : ' (chưa đạt).')
    );
  }
  return (
    <>
      <Panel
        title="Bài kiểm tra"
        subtitle="Mỗi bài có số lượt làm, thời gian và giờ mở/đóng do giảng viên đặt. Bài có giới hạn thời gian sẽ tự nộp khi hết giờ."
      >
        <Notice {...action} />
        <LoadState resource={attempts}>
          {attempts.data && (
            <div className="itemlist">
              {quizzes.length ? (
                quizzes.map(quiz => {
                  const mine = attempts.data.filter(item => item.quizId === quiz.id);
                  const latest = mine[0];
                  const settings = quiz.settings || { maxAttempts: 1 };
                  const left = settings.maxAttempts - mine.length;
                  const notOpen = settings.openAt && apiTimestamp(settings.openAt) > Date.now();
                  const closed =
                    quiz.status === 'Closed' ||
                    (settings.closeAt && apiTimestamp(settings.closeAt) < Date.now());
                  const canTake = left > 0 && !closed && !notOpen;
                  return (
                    <div className="item" key={quiz.id}>
                      <div>
                        <b>{quiz.title}</b>
                        <small>{quiz.description || `${quiz.questionCount ?? 0} câu hỏi`}</small>
                        <small>{settingsSummary(quiz.settings)}</small>
                        <small>
                          Đã làm {mine.length}/{settings.maxAttempts} lượt
                          {mine.length > 0 &&
                            ` · điểm cao nhất ${Math.max(...mine.map(item => item.score))}/10`}
                        </small>
                        {closed && <small>Bài kiểm tra đã đóng</small>}
                        {notOpen && <small>Chưa tới giờ mở</small>}
                      </div>
                      <div className="stack">
                        {latest && (
                          <button
                            className="btn outline"
                            disabled={action.busy}
                            onClick={() => (setResultId(latest.id), setTaking(null))}
                          >
                            Xem kết quả lượt {latest.attemptNo}
                          </button>
                        )}
                        {(canTake || !latest) && (
                          <button
                            className="btn primary"
                            disabled={action.busy || attempts.loading || !!taking || !canTake}
                            onClick={() => open(quiz.id)}
                          >
                            {closed
                              ? 'Đã đóng'
                              : notOpen
                                ? 'Chưa mở'
                                : taking?.id === quiz.id
                                  ? 'Đang làm bài'
                                  : latest
                                    ? `Làm lại (còn ${left} lượt)`
                                    : 'Làm bài'}
                          </button>
                        )}
                      </div>
                    </div>
                  );
                })
              ) : (
                <Empty>Giảng viên chưa phát hành bài kiểm tra nào.</Empty>
              )}
            </div>
          )}
        </LoadState>
        {taking && !taking.questions.length && taking.info?.requiresStart && (
          <div className="stack quiz-take">
            <h3>{taking.title}</h3>
            {taking.description && <p>{taking.description}</p>}
            <p>
              Thời gian làm bài: <b>{taking.info.timeLimitMinutes} phút</b>, tính từ lúc bấm Bắt đầu. Lượt{' '}
              {taking.info.attemptsUsed + 1}/{taking.info.maxAttempts}.
              {taking.info.closeAt && ` Bài đóng lúc ${formatTime(taking.info.closeAt)}.`}
            </p>
            <p className="muted">
              Hết giờ bài sẽ tự nộp; câu chưa trả lời tính sai. Không đóng trình duyệt khi đang làm.
            </p>
            <div className="actions">
              <button className="btn primary" disabled={action.busy} onClick={start}>
                Bắt đầu làm bài
              </button>
              <button className="btn outline" onClick={() => setTaking(null)}>
                Để sau
              </button>
            </div>
          </div>
        )}
        {taking && taking.questions.length > 0 && (
          <form className="stack quiz-take" onSubmit={submit}>
            <fieldset className="stack" disabled={action.busy}>
              <h3>{taking.title}</h3>
              {taking.info?.deadlineAt && (
                <Countdown
                  deadline={taking.info.deadlineAt}
                  offset={taking.clockOffset}
                  onExpire={() => submit(null, true)}
                />
              )}
              {taking.description && <p>{taking.description}</p>}
              <p className="muted">
                Đã trả lời {taking.questions.filter(q => answerPayload(q, answers[q.id])).length}/
                {taking.questions.length} câu.
                {taking.info?.attemptId
                  ? ' Nếu lỡ tải lại trang, bấm Làm bài để tiếp tục đúng lượt này (lựa chọn chưa nộp sẽ mất).'
                  : ' Lựa chọn chưa nộp sẽ mất khi đóng bài, rời màn hình hoặc làm mới trang.'}
              </p>
              {taking.questions.map((question, index) => (
                <fieldset className="question-item" key={question.id}>
                  <legend>
                    Câu {index + 1}. {question.content}
                    {question.type === 'Multi' && <small className="muted"> (chọn tất cả đáp án đúng)</small>}
                  </legend>
                  {question.options.map(option => {
                    const multi = question.type === 'Multi';
                    const current = answers[question.id];
                    const checked = multi ? (current || []).includes(option.id) : current === option.id;
                    return (
                      <label className="checkboxline" key={option.id}>
                        <input
                          required={!taking.info?.attemptId && !multi}
                          type={multi ? 'checkbox' : 'radio'}
                          name={`quiz-question-${question.id}`}
                          checked={checked}
                          onChange={() =>
                            setAnswers({
                              ...answers,
                              [question.id]: multi
                                ? checked
                                  ? (current || []).filter(id => id !== option.id)
                                  : [...(current || []), option.id]
                                : option.id,
                            })
                          }
                        />
                        <span>{option.content}</span>
                      </label>
                    );
                  })}
                </fieldset>
              ))}
              <div className="actions">
                <button className="btn primary">Nộp bài</button>
                {!taking.info?.attemptId && (
                  <button
                    className="btn outline"
                    type="button"
                    onClick={() => {
                      setTaking(null);
                      setAnswers({});
                    }}
                  >
                    Đóng bài chưa nộp
                  </button>
                )}
              </div>
            </fieldset>
          </form>
        )}
      </Panel>
      {resultId && <ResultDetail key={resultId} token={token} attemptId={resultId} student />}
    </>
  );
}

// Đồng hồ đếm ngược theo giờ máy chủ (offset = giờ máy chủ - giờ máy người dùng lúc tải đề).
function Countdown({ deadline, offset, onExpire }) {
  const end = apiTimestamp(deadline);
  const [now, setNow] = useState(() => Date.now() + offset);
  const fired = useRef(false);
  const expire = useRef(onExpire);
  expire.current = onExpire;
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now() + offset), 500);
    return () => clearInterval(timer);
  }, [offset]);
  const remaining = end - now;
  useEffect(() => {
    if (remaining <= 0 && !fired.current) {
      fired.current = true;
      expire.current();
    }
  }, [remaining]);
  return (
    <p className={`countdown ${remaining < 60_000 ? 'urgent' : ''}`} role="timer" aria-live="off">
      Thời gian còn lại: <b>{formatCountdown(remaining)}</b>
    </p>
  );
}
