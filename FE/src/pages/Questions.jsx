import React, { useState } from 'react';
import { api } from '../api.js';
import { Empty, Field, LoadState, Notice, Panel, Tag, useAction, useLoad } from '../shared.jsx';
import {
  changeQuestionType,
  DIFFICULTIES,
  emptyQuestion,
  filterQuestions,
  QUESTION_STATUS,
  QUESTION_TYPES,
  validateQuestion,
} from '../utils.js';

export function QuestionBank({ courseId, token, topics, materials = [], questions, onChange }) {
  const categories = useLoad(
    signal => api(`/api/courses/${courseId}/question-categories`, { token, signal }),
    [courseId, token]
  );
  const [categoryFilter, setCategoryFilter] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const [form, setForm] = useState(emptyQuestion),
    [editingId, setEditingId] = useState(null);
  const [topicId, setTopicId] = useState('');
  const [filters, setFilters] = useState({ search: '', status: '', topicId: '', source: '', difficulty: '' });
  const action = useAction();
  const selectedTopic = topics.some(topic => String(topic.id) === topicId)
    ? topicId
    : String(topics[0]?.id || '');
  function cancel() {
    setEditingId(null);
    setForm(emptyQuestion());
  }
  function edit(question) {
    setEditingId(question.id);
    setTopicId(String(question.topicId));
    const correct = question.options
      .map((option, index) => (option.isCorrect ? index : -1))
      .filter(i => i >= 0);
    setForm({
      type: question.type || 'Single',
      content: question.content,
      explanation: question.explanation || '',
      difficulty: question.difficulty || '',
      categoryId: question.categoryId ? String(question.categoryId) : '',
      options: question.options.map(option => option.content),
      correct: question.type === 'Multi' ? correct : (correct[0] ?? 0),
    });
    document.getElementById('question-editor')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
  async function save(event) {
    event.preventDefault();
    await action.run(async () => {
      const error = validateQuestion(form);
      if (error) throw new Error(error);
      if (!selectedTopic) throw new Error('Tạo và chọn chủ đề trước khi soạn câu hỏi.');
      const isCorrect = index =>
        Array.isArray(form.correct) ? form.correct.includes(index) : index === form.correct;
      const body = {
        type: form.type,
        content: form.content.trim(),
        explanation: form.explanation.trim(),
        difficulty: form.difficulty,
        categoryId: form.categoryId ? Number(form.categoryId) : null,
        options: form.options.map((content, index) => ({
          content: content.trim(),
          isCorrect: isCorrect(index),
        })),
        ...(!editingId ? { courseId, topicId: Number(selectedTopic) } : {}),
      };
      await api(editingId ? `/api/questions/${editingId}` : '/api/questions', {
        token,
        method: editingId ? 'PUT' : 'POST',
        body,
      });
      cancel();
      onChange();
    }, 'Đã lưu câu hỏi Draft. Kiểm tra trước khi duyệt.');
  }
  async function approve(id) {
    await action.run(async () => {
      await api(`/api/questions/${id}/approve`, { token, method: 'POST' });
      if (editingId === id) cancel();
      onChange();
    }, 'Đã duyệt câu hỏi. Câu hỏi Approved có thể được đưa vào Quiz.');
  }
  async function reject(id) {
    if (!window.confirm('Loại câu hỏi Draft này? Câu bị loại không thể duyệt hay đưa vào Quiz.')) return;
    await action.run(async () => {
      await api(`/api/questions/${id}/reject`, { token, method: 'POST' });
      if (editingId === id) cancel();
      onChange();
    }, 'Đã loại câu hỏi khỏi danh sách có thể duyệt.');
  }
  async function duplicate(id) {
    await action.run(async () => {
      await api(`/api/questions/${id}/duplicate`, { token, method: 'POST' });
      onChange();
    }, 'Đã nhân bản thành câu Draft mới.');
  }
  async function assignCategory(id, categoryId) {
    await action.run(async () => {
      await api(`/api/questions/${id}/category`, {
        token,
        method: 'PUT',
        body: { categoryId: categoryId ? Number(categoryId) : null },
      });
      onChange();
      categories.reload();
    });
  }
  const categoryList = categories.data || [];
  const visible = filterQuestions(questions, filters).filter(
    question =>
      (!typeFilter || (question.type || 'Single') === typeFilter) &&
      (!categoryFilter ||
        (categoryFilter === 'none' ? !question.categoryId : String(question.categoryId) === categoryFilter))
  );
  const isCorrectIndex = index =>
    Array.isArray(form.correct) ? form.correct.includes(index) : form.correct === index;
  const toggleCorrect = index =>
    setForm({
      ...form,
      correct:
        form.type === 'Multi'
          ? isCorrectIndex(index)
            ? form.correct.filter(i => i !== index)
            : [...form.correct, index].sort()
          : index,
    });
  return (
    <>
      <Panel
        title="Ngân hàng câu hỏi"
        subtitle="Soạn hoặc nhận câu hỏi AI → kiểm tra bản nháp → duyệt → chọn cho bài kiểm tra."
      >
        <Notice {...action} />
        {!topics.length ? (
          <Empty>Thêm chủ đề ở mục Chủ đề & học liệu để bắt đầu soạn câu hỏi.</Empty>
        ) : (
          <form className="editor" id="question-editor" onSubmit={save}>
            <fieldset className="stack" disabled={action.busy}>
              <h3>{editingId ? `Sửa câu hỏi #${editingId}` : 'Soạn câu hỏi mới'}</h3>
              <div className="formgrid">
                <Field label="Chủ đề">
                  <select
                    required
                    disabled={!!editingId}
                    value={selectedTopic}
                    onChange={event => setTopicId(event.target.value)}
                  >
                    {topics.map(topic => (
                      <option key={topic.id} value={topic.id}>
                        {topic.name}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="Độ khó">
                  <select
                    value={form.difficulty}
                    onChange={event => setForm({ ...form, difficulty: event.target.value })}
                  >
                    <option value="">Chưa xác định</option>
                    {Object.entries(DIFFICULTIES).map(([key, label]) => (
                      <option key={key} value={key}>
                        {label}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="Loại câu hỏi">
                  <select
                    value={form.type}
                    onChange={event => setForm(changeQuestionType(form, event.target.value))}
                  >
                    {Object.entries(QUESTION_TYPES).map(([key, label]) => (
                      <option key={key} value={key}>
                        {label}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="Danh mục">
                  <select
                    value={form.categoryId}
                    onChange={event => setForm({ ...form, categoryId: event.target.value })}
                  >
                    <option value="">Chưa phân loại</option>
                    {categoryList.map(category => (
                      <option key={category.id} value={category.id}>
                        {category.name}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
              <Field label="Nội dung câu hỏi">
                <textarea
                  required
                  rows={3}
                  maxLength={4000}
                  value={form.content}
                  onChange={event => setForm({ ...form, content: event.target.value })}
                />
              </Field>
              <span className="muted">
                {form.type === 'Multi'
                  ? 'Nhập 4–6 phương án, đánh dấu ít nhất 2 đáp án đúng (sinh viên phải chọn đúng toàn bộ).'
                  : form.type === 'TrueFalse'
                    ? 'Chọn phương án đúng: Đúng hoặc Sai.'
                    : 'Nhập đủ 4 phương án và chọn một đáp án đúng.'}
              </span>
              {form.options.map((option, index) => (
                <div className="answer-editor" key={index}>
                  <label>
                    <input
                      type={form.type === 'Multi' ? 'checkbox' : 'radio'}
                      name="question-correct"
                      checked={isCorrectIndex(index)}
                      onChange={() => toggleCorrect(index)}
                    />
                    Đúng {String.fromCharCode(65 + index)}
                  </label>
                  <input
                    aria-label={`Phương án ${String.fromCharCode(65 + index)}`}
                    required
                    maxLength={2000}
                    readOnly={form.type === 'TrueFalse'}
                    value={option}
                    onChange={event =>
                      setForm({
                        ...form,
                        options: form.options.map((value, position) =>
                          position === index ? event.target.value : value
                        ),
                      })
                    }
                  />
                </div>
              ))}
              {form.type === 'Multi' && (
                <div className="actions">
                  <button
                    className="mini"
                    type="button"
                    disabled={form.options.length >= 6}
                    onClick={() => setForm({ ...form, options: [...form.options, ''] })}
                  >
                    + Thêm phương án
                  </button>
                  <button
                    className="mini"
                    type="button"
                    disabled={form.options.length <= 4}
                    onClick={() =>
                      setForm({
                        ...form,
                        options: form.options.slice(0, -1),
                        correct: form.correct.filter(i => i < form.options.length - 1),
                      })
                    }
                  >
                    − Bớt phương án
                  </button>
                </div>
              )}
              <Field label="Giải thích đáp án">
                <textarea
                  rows={2}
                  maxLength={4000}
                  value={form.explanation}
                  onChange={event => setForm({ ...form, explanation: event.target.value })}
                />
              </Field>
              <div className="actions">
                <button className="btn primary">Lưu Draft</button>
                {editingId && (
                  <button className="btn outline" type="button" onClick={cancel}>
                    Hủy sửa
                  </button>
                )}
              </div>
            </fieldset>
          </form>
        )}
        <div className="question-filters filters">
          <Field label="Tìm câu hỏi">
            <input
              type="search"
              value={filters.search}
              onChange={event => setFilters({ ...filters, search: event.target.value })}
              placeholder="Nội dung câu hỏi"
            />
          </Field>
          <Field label="Trạng thái">
            <select
              value={filters.status}
              onChange={event => setFilters({ ...filters, status: event.target.value })}
            >
              <option value="">Tất cả trạng thái</option>
              <option value="Draft">Draft</option>
              <option value="Approved">Approved</option>
              <option value="Rejected">Đã loại</option>
            </select>
          </Field>
          <Field label="Chủ đề">
            <select
              value={filters.topicId}
              onChange={event => setFilters({ ...filters, topicId: event.target.value })}
            >
              <option value="">Tất cả chủ đề</option>
              {topics.map(topic => (
                <option key={topic.id} value={topic.id}>
                  {topic.name}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Nguồn câu hỏi">
            <select
              value={filters.source}
              onChange={event => setFilters({ ...filters, source: event.target.value })}
            >
              <option value="">Tất cả nguồn</option>
              <option value="Manual">Thủ công</option>
              <option value="AI">AI</option>
            </select>
          </Field>
          <Field label="Độ khó">
            <select
              value={filters.difficulty}
              onChange={event => setFilters({ ...filters, difficulty: event.target.value })}
            >
              <option value="">Tất cả độ khó</option>
              <option value="Unspecified">Chưa xác định</option>
              {Object.entries(DIFFICULTIES).map(([key, label]) => (
                <option key={key} value={key}>
                  {label}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Loại câu">
            <select value={typeFilter} onChange={event => setTypeFilter(event.target.value)}>
              <option value="">Tất cả loại</option>
              {Object.entries(QUESTION_TYPES).map(([key, label]) => (
                <option key={key} value={key}>
                  {label}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Danh mục">
            <select value={categoryFilter} onChange={event => setCategoryFilter(event.target.value)}>
              <option value="">Tất cả danh mục</option>
              <option value="none">Chưa phân loại</option>
              {categoryList.map(category => (
                <option key={category.id} value={category.id}>
                  {category.name} ({category.questionCount})
                </option>
              ))}
            </select>
          </Field>
          <button
            className="btn outline"
            onClick={() => {
              setFilters({ search: '', status: '', topicId: '', source: '', difficulty: '' });
              setTypeFilter('');
              setCategoryFilter('');
            }}
          >
            Xóa bộ lọc
          </button>
        </div>
        <p className="muted">
          {visible.length}/{questions.length} câu hỏi trong khóa học.
        </p>
        {visible.length ? (
          visible.map(question => (
            <article className="question-item" key={question.id}>
              <div className="question-top">
                <b>
                  #{question.id} · {question.content}
                </b>
                <Tag ok={question.status === 'Approved'}>
                  {question.source === 'Manual' ? 'Thủ công' : question.source} ·{' '}
                  {QUESTION_STATUS[question.status] || question.status}
                </Tag>
              </div>
              <small className="muted">
                {topics.find(topic => topic.id === question.topicId)?.name} · Độ khó:{' '}
                {DIFFICULTIES[question.difficulty] || 'Chưa xác định'} ·{' '}
                {QUESTION_TYPES[question.type || 'Single']}
                {question.duplicateOfId && ` · Có thể trùng câu #${question.duplicateOfId}`}
              </small>
              {question.materialId && (
                <p className="source-reference">
                  Nguồn:{' '}
                  {materials.find(material => material.id === question.materialId)?.title ||
                    `Học liệu #${question.materialId}`}
                  {question.sourceChunkIndex != null && ` · Đoạn ${question.sourceChunkIndex}`}
                  {question.sourceStartCharacter != null &&
                    question.sourceEndCharacter != null &&
                    ` · Ký tự ${(question.sourceStartCharacter + 1).toLocaleString('vi-VN')}–${question.sourceEndCharacter.toLocaleString('vi-VN')}`}
                </p>
              )}
              <ol type="A">
                {question.options.map(option => (
                  <li className={option.isCorrect ? 'correct' : ''} key={option.id}>
                    {option.content}
                    {option.isCorrect && ' ✓ Đáp án đúng'}
                  </li>
                ))}
              </ol>
              {question.explanation && <p className="explanation">Giải thích: {question.explanation}</p>}
              <div className="actions">
                <select
                  aria-label="Danh mục"
                  className="inline-select"
                  value={question.categoryId || ''}
                  disabled={action.busy}
                  onChange={event => assignCategory(question.id, event.target.value)}
                >
                  <option value="">Chưa phân loại</option>
                  {categoryList.map(category => (
                    <option key={category.id} value={category.id}>
                      {category.name}
                    </option>
                  ))}
                </select>
                <button className="mini" disabled={action.busy} onClick={() => duplicate(question.id)}>
                  Nhân bản
                </button>
              </div>
              {question.status === 'Draft' && (
                <div className="actions">
                  <button className="btn outline" disabled={action.busy} onClick={() => edit(question)}>
                    Sửa Draft
                  </button>
                  <button
                    className="btn outline"
                    disabled={action.busy || editingId === question.id}
                    onClick={() => approve(question.id)}
                  >
                    Duyệt câu hỏi
                  </button>
                  <button
                    className="btn outline"
                    disabled={action.busy || editingId === question.id}
                    onClick={() => reject(question.id)}
                  >
                    Loại câu hỏi
                  </button>
                </div>
              )}
            </article>
          ))
        ) : (
          <Empty>
            {questions.length
              ? 'Không có câu hỏi khớp bộ lọc.'
              : 'Chưa có câu hỏi. Soạn thủ công hoặc sinh bản nháp bằng Gemini từ học liệu có văn bản.'}
          </Empty>
        )}
      </Panel>
      <CategoryManager courseId={courseId} token={token} categories={categories} />
      <QuestionImport courseId={courseId} token={token} topics={topics} onChange={onChange} />
    </>
  );
}

function CategoryManager({ courseId, token, categories }) {
  const [name, setName] = useState('');
  const action = useAction();
  async function add(event) {
    event.preventDefault();
    await action.run(async () => {
      await api(`/api/courses/${courseId}/question-categories`, { token, method: 'POST', body: { name } });
      setName('');
      categories.reload();
    }, 'Đã tạo danh mục.');
  }
  async function remove(category) {
    if (!window.confirm(`Xóa danh mục "${category.name}"? Câu hỏi trong đó chuyển về Chưa phân loại.`))
      return;
    await action.run(async () => {
      await api(`/api/question-categories/${category.id}`, { token, method: 'DELETE' });
      categories.reload();
    }, 'Đã xóa danh mục.');
  }
  return (
    <Panel
      title="Danh mục câu hỏi"
      subtitle="Nhóm câu hỏi trong ngân hàng (giống Question categories của Moodle)."
    >
      <Notice {...action} />
      <form onSubmit={add} className="actions">
        <input
          required
          maxLength={100}
          value={name}
          placeholder="Tên danh mục"
          onChange={e => setName(e.target.value)}
        />
        <button className="btn outline" disabled={action.busy}>
          Thêm danh mục
        </button>
      </form>
      <LoadState resource={categories}>
        {categories.data && (
          <div className="file-list section-gap">
            {categories.data.length ? (
              categories.data.map(category => (
                <span className="chip" key={category.id}>
                  {category.name} ({category.questionCount})
                  <button
                    className="mini"
                    disabled={action.busy}
                    onClick={() => remove(category)}
                    aria-label="Xóa danh mục"
                  >
                    ×
                  </button>
                </span>
              ))
            ) : (
              <span className="muted">Chưa có danh mục.</span>
            )}
          </div>
        )}
      </LoadState>
    </Panel>
  );
}

// Dùng lại câu hỏi từ khóa học khác của cùng giảng viên: sao chép thành câu Draft.
function QuestionImport({ courseId, token, topics, onChange }) {
  const courses = useLoad(signal => api('/api/courses', { token, signal }), [token]);
  const [sourceId, setSourceId] = useState('');
  const [source, setSource] = useState(null);
  const [picked, setPicked] = useState([]);
  const [topicId, setTopicId] = useState('');
  const action = useAction();
  async function load(id) {
    setSourceId(id);
    setPicked([]);
    setSource(null);
    if (!id) return;
    await action.run(async () => setSource(await api(`/api/courses/${id}/questions`, { token })));
  }
  async function importSelected() {
    await action.run(async () => {
      const target = topicId || String(topics[0]?.id || '');
      if (!target) throw new Error('Tạo chủ đề trước khi nhập câu hỏi.');
      if (!picked.length) throw new Error('Chọn ít nhất một câu hỏi.');
      await api(`/api/courses/${courseId}/questions/import`, {
        token,
        method: 'POST',
        body: { topicId: Number(target), questionIds: picked },
      });
      setPicked([]);
      onChange();
    }, 'Đã sao chép câu hỏi thành Draft trong khóa này.');
  }
  const others = (courses.data || []).filter(course => course.id !== courseId);
  return (
    <Panel
      title="Dùng lại câu hỏi từ khóa khác"
      subtitle="Chọn câu hỏi trong khóa học khác bạn phụ trách để sao chép sang khóa này (thành câu Draft)."
    >
      <Notice {...action} />
      <div className="formgrid">
        <Field label="Khóa học nguồn">
          <select value={sourceId} onChange={e => load(e.target.value)}>
            <option value="">Chọn khóa học</option>
            {others.map(course => (
              <option key={course.id} value={course.id}>
                {course.code} – {course.title}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Chủ đề đích">
          <select value={topicId} onChange={e => setTopicId(e.target.value)}>
            {topics.map(topic => (
              <option key={topic.id} value={topic.id}>
                {topic.name}
              </option>
            ))}
          </select>
        </Field>
      </div>
      {source && (
        <div className="stack section-gap">
          {source.filter(q => q.status !== 'Rejected').length ? (
            source
              .filter(q => q.status !== 'Rejected')
              .map(q => (
                <label className="checkboxline" key={q.id}>
                  <input
                    type="checkbox"
                    checked={picked.includes(q.id)}
                    onChange={() =>
                      setPicked(picked.includes(q.id) ? picked.filter(id => id !== q.id) : [...picked, q.id])
                    }
                  />
                  <span>
                    #{q.id} · {q.content}{' '}
                    <small className="muted">({QUESTION_TYPES[q.type || 'Single']})</small>
                  </span>
                </label>
              ))
          ) : (
            <Empty>Khóa nguồn chưa có câu hỏi.</Empty>
          )}
          <button className="btn primary" disabled={action.busy || !picked.length} onClick={importSelected}>
            Sao chép {picked.length} câu hỏi
          </button>
        </div>
      )}
    </Panel>
  );
}
