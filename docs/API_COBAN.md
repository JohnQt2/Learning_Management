# API LMS-AI

Đối chiếu Controllers/DTO/Services ngày 29/12/2026. Base URL local: `http://localhost:5088`; Swagger Development: `/swagger`. Các ID/JSON dưới đây minh họa contract, không phải dữ liệu seed hoặc kết quả live.

## Quy ước

JSON dùng camelCase; request JSON gửi `Content-Type: application/json`. Endpoint bảo vệ cần `Authorization: Bearer <accessToken>`. JWT có thời hạn 8 giờ; logout, đổi mật khẩu và khóa/mở khóa thu hồi token cũ của tài khoản.

`Owner` là Lecturer sở hữu Course liên quan. `Member` là Student đang ghi danh, Lecturer sở hữu hoặc Admin. Quyền được kiểm tra ở Backend. Đăng ký công khai luôn tạo Student; Admin chỉ có endpoint tạo Lecturer, không có API đổi role/tạo Admin.

Response không chứa password hash, SecurityVersion, key AI/JWT, physical storage path. Quiz trả `revision` để client gửi lại khi lưu/phát hành (chống ghi đè giữa hai cửa sổ). Date/time là UTC theo nghiệp vụ; dữ liệu legacy không biết ngày tạo/upload trả null. Frontend chuẩn hóa timestamp do provider trả thiếu timezone thành UTC.

Phần lớn danh sách trả mảng; Admin users trả envelope phân trang. Không tự áp dụng phân trang/query filter của Admin vào endpoint khác.

## Health và tài khoản

| Method | Endpoint | Quyền | Thành công / contract |
|---|---|---|---|
| GET | `/api/health` | Public | 200: `{status,provider,version,aiEnabled,aiMode}`; mode chỉ có giá trị trong Development |
| GET | `/api/health/ready` | Public | 200 `{status:"ready"}`; 503 body rỗng nếu DB lỗi/pending migrations |
| POST | `/api/auth/register` | Public, mặc định tắt (403); bật bằng `Auth__AllowSelfRegistration=true` | 201: `{username,fullName,password,email?}` → LoginResponse |
| POST | `/api/auth/login` | Public | 200: `{username,password}` → LoginResponse |
| GET | `/api/auth/me` | Login | 200: AccountProfileDto |
| PUT | `/api/auth/me` | Login | 200: `{fullName,email}` → AccountProfileDto |
| POST | `/api/auth/change-password` | Login | 204: `{currentPassword,newPassword}`, cần đăng nhập lại |
| POST | `/api/auth/logout` | Login | 204, không cần body; thu hồi token |

Username đăng ký/tạo Lecturer được trim/chuyển chữ thường, dài 3–40, thuộc `a-z0-9_.-`. Họ tên 2–100; mật khẩu 8–128; email tùy chọn, tối đa 254 ký tự và cần đúng dạng. Email rỗng thành null. PUT profile không đổi username/role/lock, bỏ email hoặc gửi null sẽ xóa email hiện tại. Seed/bootstrap có chính sách mật khẩu riêng tại [ENV_SETUP](ENV_SETUP.md).

LoginResponse:

```json
{"accessToken":"<JWT>","userId":3,"role":"Student","displayName":"Sinh viên","expiresAtUtc":"2026-10-29T15:00:00Z"}
```

AccountProfileDto:

```json
{
  "userId":3,"username":"student01","fullName":"Sinh viên","role":"Student","isLocked":false,
  "email":"student@example.edu","createdAt":"2026-10-29T07:00:00Z",
  "courses":[{"courseId":10,"code":"IT101","title":"Lập trình Web","relationship":"Enrolled","enrolledAt":"2026-10-29T08:00:00Z"}]
}
```

Lecturer có relationship Teaching và enrolledAt null; Admin có danh sách courses rỗng. Login/register dùng chung rate limit mặc định 30 request/phút/IP.

## Course, Enrollment và Topic

| Method | Endpoint | Quyền | Thành công / contract |
|---|---|---|---|
| GET | `/api/courses` | Login | 200 CourseDto[]; Student đã tham gia, Lecturer sở hữu, Admin tất cả |
| GET | `/api/courses/{id}` | Member | 200 CourseDto |
| POST | `/api/courses` | Lecturer | 201 `{code,title,description?}` → CourseDto |
| PUT | `/api/courses/{id}` | Owner | 200 `{title,description?}` → CourseDto |
| POST | `/api/courses/enroll` | Student | 200 `{joinCode}` → EnrollmentDto |
| POST | `/api/courses/{id}/enroll` | Student | 200 endpoint tương thích nhận thêm ID; vẫn cần JoinCode |
| GET | `/api/courses/{id}/students` | Owner | 200 EnrollmentStudentDto[] |
| GET | `/api/courses/{id}/topics` | Member | 200 TopicDto[] |
| POST | `/api/courses/{id}/topics` | Owner | 201 `{name}` → TopicDto |
| PUT | `/api/courses/{id}/topics/{topicId}` | Owner | 200 `{name}` → TopicDto |

CourseCode duy nhất, chuẩn hóa chữ hoa, tối đa 40; tên Course 1–150, mô tả tối đa 2000. JoinCode ngẫu nhiên 8 ký tự, so khớp không phân biệt hoa/thường. Sai mã → 404; mã rỗng → 400; ghi danh lặp → 409. CourseDto.joinCode chỉ có với owner; Student/Admin nhận null.

```json
{"id":10,"code":"IT101","title":"Lập trình Web","description":"Cơ bản","joinCode":"ABCD2345","lecturerId":2,"enrollmentCount":1}
```

EnrollmentDto: `{courseId,studentId,enrolledAt}`. TopicDto: `{id,courseId,name}`; tên Topic 1–150. Sửa Course không đổi code/JoinCode.

Roster:

```json
[{
  "studentId":3,"username":"student01","fullName":"Sinh viên","enrolledAt":"2026-10-29T08:00:00Z",
  "email":"student@example.edu","isLocked":false,"publishedQuizCount":2,"completedQuizCount":1,
  "quizCompletionPercent":50,"averageScore":0,"learningStatus":"InProgress"
}]
```

LearningStatus là NotStarted/InProgress/Completed theo Quiz Published đã nộp. Chưa có bài nộp thì averageScore null; không suy diễn tiến độ đọc tài liệu.

## Học liệu

| Method | Endpoint | Quyền | Thành công / contract |
|---|---|---|---|
| GET | `/api/courses/{courseId}/materials` | Member | 200 MaterialDto[], bỏ học liệu xóa mềm |
| POST | `/api/courses/{courseId}/materials` | Owner | 201 multipart: `file`, `topicId` → MaterialDto |
| GET | `/api/materials/upload-policy` | Login | 200 `{maxUploadBytes,extensions,maxPreviewCharacters,supportedExtensions}` |
| GET | `/api/materials/capabilities` | Login | Alias upload-policy |
| GET | `/api/materials/{id}/extracted-text` | Member | 200 MaterialTextDto |
| GET | `/api/materials/{id}/download` | Member | 200 stream file + Content-Disposition |
| POST | `/api/materials/{id}/extract` | Owner | 200 trích xuất lại tệp gốc → MaterialDto |
| DELETE | `/api/materials/{id}` | Owner | 204 xóa mềm, giữ file/reference lịch sử |

Hỗ trợ .txt/.md UTF-8, .pdf có lớp chữ, .docx và .pptx. Upload kiểm tra tên/extension, MIME phù hợp và cấu trúc thật; MIME generic hoặc thiếu vẫn phải qua parser. File vật lý dùng tên Backend tạo, không phục vụ Uploads công khai.

Giới hạn file mặc định 5.000.000 byte; request multipart là MaxUploadBytes + 65536. File rỗng/quá lớn/sai định dạng → 400; vượt trần request máy chủ có thể → 413. Giới hạn giải nén, số entry, trang PDF và ký tự trích xuất theo Storage config. PDF scan/slide chỉ có ảnh trả NeedsOcr hoặc NoText; OCR chưa có.

MaterialDto:

```json
{
  "id":30,"courseId":10,"topicId":20,"title":"lesson.docx","originalFileName":"lesson.docx","canGenerateAI":true,
  "fileFormat":"docx","contentType":"application/vnd.openxmlformats-officedocument.wordprocessingml.document",
  "sizeBytes":12000,"uploadedById":2,"uploadedAt":"2026-10-29T08:30:00Z",
  "extractionStatus":"Extracted","extractionMessage":"Đã trích xuất văn bản.","extractedCharacterCount":2500
}
```

sizeBytes/uploadedById/uploadedAt có thể null ở học liệu cũ. fileFormat là extension không có dấu chấm. Trích xuất lại cập nhật text/metadata biết được nhưng không tự điền uploader/ngày upload legacy. canGenerateAI phản ánh có text; không xác nhận Gemini đã cấu hình hoặc model khả dụng.

MaterialTextDto: `{materialId,text,status,message,truncated,characterCount}`. Preview tối đa 30000 đơn vị UTF-16 mặc định, báo rõ phần bị cắt; characterCount là độ dài nguồn đầy đủ. Deleted material không còn list/preview/download/newAI; câu hỏi và kết quả cũ vẫn tồn tại. DELETE lặp của owner vẫn trả 204.

## Gemini

| Method | Endpoint | Quyền | Thành công / contract |
|---|---|---|---|
| GET | `/api/ai/questions/status` | Lecturer | 200 cấu hình đã làm sạch, không gọi Google |
| POST | `/api/ai/questions/plan` | Owner material | 200 GenerateRequest → AiGenerationPlanDto; không gọi Google |
| POST | `/api/ai/questions/generate` | Owner material | 200 GenerateRequest → QuestionDto[] Draft |

GenerateRequest: `{"materialId":30,"count":3,"difficulty":"Medium"}`. count 3–10; difficulty Easy/Medium/Hard; cần text trích xuất hợp lệ. Độ khó nội bộ mỗi chunk có thể phân bổ ít câu hơn minimum công khai.

Status trả enabled, mode, model, maxSourceCharacters, maxGenerationChunks, maxProviderRequests, maxRetries, timeoutSeconds, generationTimeoutSeconds, minQuestionCount, maxQuestionCount, message. enabled chỉ phản ánh cấu hình, không kiểm tra Google.

Plan minh họa:

```json
{
  "materialId":30,"totalSourceCharacters":2500,"chunkCount":1,"providerRequestLimit":4,
  "maxRetries":1,"generationTimeoutSeconds":240,
  "chunks":[{"index":1,"startCharacter":0,"endCharacter":2500,"questionCount":3}]
}
```

Ranges dùng UTF-16, start bao gồm/end không bao gồm, index từ 1. Planner phủ toàn bộ nguồn đúng thứ tự hoặc báo 400 trước gọi; không âm thầm truncate. Mặc định 16000 ký tự/đoạn, 3 đoạn, 4 lần gửi tổng cộng gồm retry. Có retry 429/503 tối đa 1 lần mỗi đoạn trong budget chung, tôn trọng Retry-After/backoff/jitter. Không retry request cố định, timeout, mạng hoặc JSON sai. Rate limit local sinh 6 lần/phút/user. [Chi tiết lỗi/cấu hình](AI_SECURITY.md).

Chỉ câu hợp lệ mới được giữ, có thể ít hơn count nếu bỏ dòng sai/trùng. Toàn bộ chunk phải thành công trước transaction lưu Draft; lỗi chunk sau không để lại câu ở chunk trước. Retry trong cùng request không lưu trùng; POST mới sau thành công là một lần sinh độc lập.

## Question bank và Quiz

| Method | Endpoint | Quyền | Thành công / contract |
|---|---|---|---|
| GET | `/api/courses/{courseId}/questions` | Owner | 200 QuestionDto[] có đáp án cho Lecturer |
| POST | `/api/questions` | Owner | 201 QuestionCreateRequest → Draft Manual |
| PUT | `/api/questions/{id}` | Owner | 200 QuestionEditRequest, chỉ Draft chưa dùng trong Quiz |
| POST | `/api/questions/{id}/approve` | Owner | 200 validate lại rồi Approved, không cần body |
| GET | `/api/courses/{courseId}/quizzes` | Member | 200 QuizDto[]; Student chỉ Published |
| POST | `/api/quizzes` | Owner | 201 `{courseId,title,description?,questionIds?}` → Draft |
| GET | `/api/quizzes/{id}/authoring` | Owner | 200 QuizAuthoringDto có câu hỏi/đáp án |
| PUT | `/api/quizzes/{id}` | Owner | 200 `{title,description?,questionIds?}`, chỉ Draft |
| POST | `/api/quizzes/{id}/publish` | Owner | 200 `{questionIds}` → Published |
| GET | `/api/quizzes/{id}` | Student đã ghi danh | 200 QuizTakeDto, chỉ Published |
| POST | `/api/quizzes/{id}/submit` | Student đã ghi danh | 200 `{answers:[{questionId,selectedOptionId}]}` → SubmitResponse |

QuestionCreateRequest:

```json
{
  "courseId":10,"topicId":20,"content":"HTTP request được tầng nào tiếp nhận?",
  "explanation":"API nhận HTTP request.","difficulty":"Easy",
  "options":[
    {"content":"API","isCorrect":true},{"content":"Database","isCorrect":false},
    {"content":"File storage","isCorrect":false},{"content":"Domain entity","isCorrect":false}
  ]
}
```

Nội dung 1–4000; giải thích Manual tùy chọn, tối đa 4000. Đúng 4 phương án khác nhau sau trim/so sánh không phân biệt hoa/thường, mỗi phương án 1–2000, đúng một isCorrect=true. Topic thuộc Course. difficulty tùy chọn: null/Easy/Medium/Hard. PUT không cần Course/Topic; bỏ/null difficulty giữ giá trị hiện có, chuỗi rỗng xóa độ khó.

QuestionDto: id, courseId, topicId, materialId?, content, explanation, status, source, options[{id,content,isCorrect}], difficulty?, sourceChunkIndex?, sourceStartCharacter?, sourceEndCharacter?. Manual không có nguồn chunk; AI giữ nguồn text trích xuất. Approved không sửa được. UI lọc theo Topic/status/source/difficulty trên danh sách thực; GET questions chưa có query filter server riêng.

QuizDto: `{id,courseId,title,status,publishedAt,description,questionCount}`. Tên 1–150, mô tả tối đa 2000, tối đa 200 câu Approved cùng Course. Draft có thể rỗng; publish cần ít nhất 1 câu, không ID trùng. POST bỏ questionIds là rỗng; PUT bỏ/null questionIds giữ lựa chọn, gửi [] xóa lựa chọn Draft. PUT bỏ/null description lưu chuỗi rỗng.

QuizAuthoringDto thêm questionIds và questions có đáp án đúng. QuizTakeDto dùng cho Student không có isCorrect/explanation:

```json
{"id":50,"title":"Quiz HTTP","questions":[{"id":40,"content":"HTTP request được tầng nào tiếp nhận?","options":[{"id":400,"content":"API"},{"id":401,"content":"Database"},{"id":402,"content":"File storage"},{"id":403,"content":"Domain entity"}]}],"description":"Cơ bản"}
```

Submit phải có đúng một câu trả lời cho mỗi câu và option đúng Question; thiếu/thừa/trùng → 400. Backend tính score = round(correctCount × 10 / totalQuestions, 2), midpoint ra xa 0; bỏ qua mọi ý định truyền score/isCorrect từ client.

```json
{"attemptId":60,"score":0,"correctCount":0,"totalQuestions":1}
```

Số lượt làm theo `maxAttempts` của Quiz (mặc định 1); hết lượt, nộp lặp hoặc cạnh tranh trả 409 cho request còn lại. Quiz thuộc chủ đề ẩn hoặc đang khóa trả 403 cho sinh viên. Attempt, StudentAnswers và recommendations lưu cùng transaction. Status/concurrency và Quiz revision ngăn stale Draft edit/publish đổi nội dung đã phát hành; revision nội bộ không thuộc request/response.

## Kết quả, dashboard và thống kê

| Method | Endpoint | Quyền | Thành công |
|---|---|---|---|
| GET | `/api/attempts/{id}/result` | Student sở hữu / Lecturer owner | 200 AttemptResultDto, chỉ Submitted |
| GET | `/api/students/me/attempts` | Student | 200 AttemptSummaryDto[] Submitted, mới trước |
| GET | `/api/students/me/recommendations` | Student | 200 RecommendationDto[] |
| GET | `/api/students/me/dashboard` | Student | 200 StudentDashboardDto |
| GET | `/api/courses/{courseId}/attempts` | Owner | 200 CourseAttemptDto[] Submitted |
| GET | `/api/courses/{courseId}/statistics` | Owner | 200 CourseStatisticsDto |

AttemptResultDto có attemptId, score, correctCount, totalQuestions, wrongCount, accuracy, topicAccuracies[{topicId,topicName,accuracy,isWeak}], recommendations và answers[{questionId,questionContent,selectedOptionContent,correctOptionContent,isCorrect,explanation,topicName}]. Đáp án/lời giải chỉ lộ sau Submit trong endpoint có quyền.

AttemptSummaryDto: `{id,quizId,quizTitle,score,submittedAt}`. CourseAttemptDto dùng attemptId thay id và thêm studentId/studentName. Hai lịch sử này giữ bài nộp đã có kể cả khi enrollment về sau bị gỡ.

RecommendationDto:

```json
{"topicId":20,"topicName":"HTTP cơ bản","materialId":30,"materialTitle":"lesson.md","accuracy":50,"courseId":10,"downloadUrl":"/api/materials/30/download","source":"RuleBased","reason":"Đúng 1/2 câu (50%), dưới ngưỡng 60%; nên ôn lại chủ đề theo quy tắc kết quả Quiz."}
```

Không có học liệu phù hợp/còn hoạt động thì materialId/materialTitle/downloadUrl null, vẫn có chủ đề và lý do. Gợi ý cá nhân tổng hợp câu trả lời Submitted trong Course hiện ghi danh; chi tiết Attempt dùng tỷ lệ của Attempt đó. Tối đa 2 học liệu/Topic, tỷ lệ đúng dưới 60%, không gọi Gemini.

Dashboard:

```json
{
  "enrolledCourseCount":1,"completedQuizCount":1,"publishedQuizCount":2,"averageScore":0,"quizCompletionPercent":50,
  "courseProgress":[{"courseId":10,"code":"IT101","title":"Lập trình Web","publishedQuizCount":2,"completedQuizCount":1,"quizCompletionPercent":50,"averageScore":0}],
  "recentAttempts":[{"id":60,"quizId":50,"quizTitle":"Quiz HTTP","score":0,"submittedAt":"2026-10-29T09:00:00Z"}],
  "weakTopics":[{"courseId":10,"courseTitle":"Lập trình Web","topicId":20,"topicName":"HTTP cơ bản","accuracy":0,"correctAnswerCount":0,"totalAnswerCount":1,"reason":"Đúng 0/1 câu (0%), dưới ngưỡng 60%; nên ôn lại chủ đề theo quy tắc kết quả Quiz."}],
  "recommendations":[]
}
```

recentAttempts tối đa 10; recommendations có contract ở trên. Dashboard/current statistics chỉ lấy người đang ghi danh và bài Submitted. Hoàn thành là số Quiz Published đã nộp / số Quiz Published, không là đọc tài liệu. Không có dữ liệu thì count=0, averageScore=null, danh sách=[]; score thật bằng 0 vẫn là số 0.

CourseStatisticsDto:

```json
{
  "courseId":10,"studentCount":2,"publishedQuizCount":1,"submittedAttemptCount":1,"averageScore":0,
  "quizStatistics":[{"quizId":50,"title":"Quiz HTTP","publishedAt":"2026-10-29T08:45:00Z","submittedStudentCount":1,"averageScore":0}],
  "studentStatistics":[
    {"studentId":3,"fullName":"Sinh viên A","completedQuizCount":1,"publishedQuizCount":1,"quizCompletionPercent":100,"averageScore":0},
    {"studentId":4,"fullName":"Sinh viên B","completedQuizCount":0,"publishedQuizCount":1,"quizCompletionPercent":0,"averageScore":null}
  ],
  "weakTopics":[{"topicId":20,"topicName":"HTTP cơ bản","accuracy":0,"incorrectAnswerCount":1,"totalAnswerCount":1,"affectedStudentCount":1,"reason":"Đúng 0/1 câu (0%), dưới ngưỡng 60%; nên ôn lại chủ đề theo quy tắc kết quả Quiz."}]
}
```

quizStatistics liệt kê Published, đếm Student đã nộp khác nhau; averageScore là trung bình bài nộp, làm tròn 2 số. Course weakTopics dùng tỷ lệ tổng dưới 60%; affectedStudentCount đếm người có ít nhất một câu sai trong chủ đề đó. Statistics không chứa option/answer key.

## Admin users

| Method | Endpoint | Thành công |
|---|---|---|
| GET | `/api/admin/users?page=1&pageSize=20&search=student&role=Student&isLocked=false` | 200 `{total,items,page,pageSize}` |
| GET | `/api/admin/users/{id}` | 200 UserDto |
| POST | `/api/admin/users/lecturers` | 201 `{username,fullName,password,email?}` → UserDto |
| PATCH | `/api/admin/users/{id}/lock` | 200 `{isLocked:true}` → UserDto |

Các endpoint trên chỉ Admin. search tìm username/fullName/email, tối đa 150 ký tự; role Admin/Lecturer/Student; isLocked bool; lọc trước phân trang, pageSize tối đa 100. UserDto có id, username, fullName, role, isLocked, email?, createdAt?. Admin không tự khóa tài khoản mình. Tạo Lecturer trả UserDto, không trả token.

## Bổ sung tháng 11/2026

Các endpoint mới; request/response cũ không đổi, chỉ thêm trường tùy chọn.

| Method | Endpoint | Quyền | Thành công / contract |
|---|---|---|---|
| PUT | `/api/materials/{id}` | Owner | 200: `{title,topicId}` → MaterialDto; tiêu đề 1–180 ký tự, Topic cùng Course; tệp gốc và văn bản trích xuất giữ nguyên |
| POST | `/api/questions/{id}/reject` | Owner | 200: QuestionDto `status:"Rejected"`; chỉ câu Draft, 409 nếu đã Approved/Rejected |
| POST | `/api/quizzes/{id}/close` | Owner | 200: QuizDto `status:"Closed"`; chỉ Quiz Published; không nhận bài nộp mới, điểm và thống kê giữ nguyên |
| DELETE | `/api/courses/{id}/students/{studentId}` | Owner | 204; xóa ghi danh, giữ Attempt; 404 nếu sinh viên không trong khóa học |
| POST | `/api/admin/users/{id}/reset-password` | Admin | 200: `{userId,username,temporaryPassword}`; mật khẩu tạm 12 ký tự, tăng SecurityVersion; 400 nếu tự đặt lại cho chính mình |

Thay đổi contract:

- QuizDto và authoring trả thêm `revision`. `PUT /api/quizzes/{id}` và `POST /api/quizzes/{id}/publish` nhận thêm `expectedRevision` (tùy chọn); khác giá trị hiện tại thì 409. Không gửi thì giữ hành vi cũ.
- Student thấy Quiz `Closed` trong danh sách để xem kết quả; `GET /api/quizzes/{id}` và submit trên Quiz đã đóng trả 409.
- Câu `Rejected` không sửa, duyệt hay chọn vào Quiz được (400/409).
- Tiến độ, dashboard và thống kê tính Quiz `Published` và `Closed`.
- Swagger (Development) có nút Authorize: dán `accessToken` từ login.

## Bổ sung đợt 4 (12/2026) – chức năng theo Moodle

Thời gian gửi/nhận theo UTC (ISO 8601). Chi tiết nghiệp vụ: FR19–FR27 trong báo cáo.

| Method | Endpoint | Quyền | Contract |
|---|---|---|---|
| GET | `/api/courses/{id}/announcements` | Member | Danh sách thông báo, ghim lên đầu |
| POST | `/api/courses/{id}/announcements` | Owner | `{title,body,isPinned}` |
| PUT / DELETE | `/api/announcements/{id}` | Owner | Sửa/ghim hoặc xóa thông báo |
| GET | `/api/courses/{id}/resources` | Member | Liên kết/video theo chủ đề; video YouTube có `embedUrl` (youtube-nocookie) |
| POST | `/api/courses/{id}/resources` | Owner | `{topicId,title,url,description?}`; chỉ nhận http/https |
| DELETE | `/api/resources/{id}` | Owner | Xóa liên kết |
| GET | `/api/courses/{id}/assignments` | Member | Sinh viên có `mySubmission`, `canSubmit`, `submitBlockedReason`; giảng viên có số bài đã nộp/đã chấm |
| POST / PUT | `/api/assignments` / `/api/assignments/{id}` | Owner | `{courseId,topicId?,title,description,allowFrom?,dueAt,cutoffAt?,allowFile,allowText,maxFiles(1–5),maxBytes(≤20MB),maxGrade}` |
| DELETE | `/api/assignments/{id}` | Owner | 409 khi đã có bài nộp |
| POST | `/api/assignments/{id}/submission` | Student | multipart: `text?`, `files[]`; nộp lại khi còn hạn thay bài cũ; sau hạn nộp = `Late`; sau cut-off/đã chấm 409 |
| DELETE | `/api/assignments/{id}/submission` | Student | Xóa bài khi còn hạn và chưa chấm |
| GET | `/api/assignments/{id}/submissions` | Owner | Bảng chấm: mọi sinh viên ghi danh kèm bài nộp |
| GET | `/api/assignments/{id}/submissions/zip` | Owner | ZIP toàn bộ bài nộp, mỗi sinh viên một thư mục |
| PUT | `/api/submissions/{id}/grade` | Owner | `{grade?,feedback?}`, 0 ≤ grade ≤ maxGrade |
| GET | `/api/submission-files/{id}/download` | Sinh viên chủ bài / Owner | Tải tệp bài nộp |
| PUT | `/api/quizzes/{id}/settings` | Owner | `{settings:{openAt,closeAt,timeLimitMinutes,maxAttempts,gradingMethod(Highest/Last),passGrade,shuffleQuestions,shuffleOptions,reviewShowDetails,reviewShowAnswers},expectedRevision}`; đổi được cả khi Quiz đã phát hành |
| POST | `/api/quizzes/{id}/start` | Student | Bắt đầu (hoặc tiếp tục) lượt làm; trả câu hỏi và `info.deadlineAt` theo giờ máy chủ |
| GET | `/api/courses/{id}/gradebook` | Owner / Student | Cột Quiz + bài tập quy về thang 10, trọng số, điểm tổng; sinh viên chỉ thấy dòng của mình |
| PUT | `/api/courses/{id}/gradebook/weights` | Owner | `{items:[{sourceType,sourceId,weight}]}`, tổng = 100 |
| GET | `/api/courses/{id}/gradebook/export` | Owner | Tệp `.xlsx` |
| GET | `/api/me/timeline` | Lecturer / Student | Hạn nộp, Quiz sắp mở/đóng, bài chờ chấm (30 ngày) và thông báo mới |

Quiz: `GET /api/quizzes/{id}` trả thêm `info` (số lượt đã làm, giờ mở/đóng, `requiresStart`). Quiz có giới hạn thời gian chỉ trả câu hỏi sau `start`; nộp quá `deadlineAt` + 60 giây thì lượt được chốt 0 điểm. Quiz có giới hạn thời gian cho nộp thiếu câu (câu trống tính sai). Kết quả bài làm trả `attemptNo`, `passed`, `detailsHidden`, `answersHidden` theo tùy chọn xem lại.

## Bổ sung đợt 5 (12/2026) – hoàn thiện theo Moodle

Chi tiết nghiệp vụ: FR19, FR27–FR38 trong báo cáo. Tài khoản do Admin cấp: mặc định `POST /api/auth/register` trả 403 (mở bằng `Auth__AllowSelfRegistration=true`) và `/api/health` có `selfRegistration:false`.

| Method | Endpoint | Quyền | Contract |
|---|---|---|---|
| POST | `/api/admin/users` | Admin | `{username,fullName,role(Student/Lecturer),password?,email?}`; bỏ trống password → trả `temporaryPassword` 12 ký tự |
| POST | `/api/admin/users/import` | Admin | `{users:[…như trên]}` ≤ 500 dòng; mỗi dòng `Created`/`Exists`/`Invalid` |
| GET | `/api/admin/ai-usage` | Admin | Số lượt gọi AI theo tính năng và khóa học |
| PUT | `/api/courses/{id}/topics/{topicId}/settings` | Owner | `{summary?,isHidden,availableFrom?,availableUntil?,requiredQuizId?,requiredScore?}` |
| PUT | `/api/courses/{id}/topics/order` | Owner | `{topicIds:[…]}` đủ mọi chủ đề của khóa |
| POST | `/api/courses/{id}/students/bulk` | Owner | `{identifiers:[username/email]}`; mỗi dòng `Enrolled`/`AlreadyEnrolled`/`NotFound`/`NotStudent`/`Locked` |
| POST | `/api/courses/{id}/copy` | Owner cả 2 khóa | `{targetCourseId}`; chép chủ đề, danh mục, học liệu, liên kết, câu hỏi, Quiz (về Draft, bỏ giờ mở/đóng), bài tập; không chép sinh viên, bài làm |
| GET / POST | `/api/courses/{id}/forum` | Member | Danh sách chủ đề / `{title,body}` |
| GET | `/api/forum/{threadId}` | Member | Chủ đề + bài viết; sinh viên không thấy nội dung bài đã ẩn |
| POST | `/api/forum/{threadId}/posts` | Member | `{body}`; báo cho tác giả chủ đề |
| PUT | `/api/forum/{threadId}/hidden`, `/api/forum-posts/{postId}/hidden` | Owner | Ẩn/hiện |
| GET | `/api/me/notifications` | Lecturer / Student | `{unreadCount,items}` 30 thông báo mới nhất |
| POST | `/api/me/notifications/read` | Lecturer / Student | `{ids?}`; bỏ trống = đánh dấu tất cả |
| POST | `/api/questions/{id}/duplicate` | Owner | Bản sao Draft |
| PUT | `/api/questions/{id}/category` | Owner | `{categoryId?}` |
| POST | `/api/courses/{id}/questions/import` | Owner | `{topicId,questionIds}` từ khóa khác của cùng giảng viên, về Draft |
| GET / POST | `/api/courses/{id}/question-categories` | Owner | Danh mục / `{name}` (duy nhất trong khóa) |
| DELETE | `/api/question-categories/{id}` | Owner | Câu hỏi trong danh mục về "không danh mục" |
| GET | `/api/quizzes/{id}/statistics` | Owner | Phân bố 10 khoảng, trung bình, trung vị; từng câu: tỉ lệ đúng, độ phân biệt (≥ 4 lượt), số lần chọn từng đáp án |
| GET / PUT | `/api/courses/{id}/ai-settings` | Owner | `{features:{Questions,Summary,Explain,Feedback}}`; mặc định chỉ bật `Questions` |
| POST | `/api/attempts/{attemptId}/questions/{questionId}/explain` | Sinh viên chủ lượt | Chỉ câu sai, khi Quiz cho xem đáp án; lưu lại, gọi lần sau không tốn AI |
| GET / POST | `/api/materials/{id}/summary` | Member / Owner | Xem / tạo tóm tắt AI của học liệu |
| POST | `/api/submissions/{id}/ai-feedback` | Owner | Bản nháp nhận xét; không gửi tên/MSSV sinh viên cho AI |

Câu hỏi có `type` = `Single` (4 lựa chọn, 1 đúng), `Multi` (4–6 lựa chọn, ≥ 2 đúng, ≥ 1 sai) hoặc `TrueFalse` (2 lựa chọn). Khi nộp Quiz, câu `Multi` gửi `selectedOptionIds`; chỉ đúng khi chọn trùng khít tập đáp án đúng. `POST /api/ai/questions/generate` nhận thêm `questionType`. Các endpoint AI dùng rate limit `ai` và trả 403 khi tính năng bị tắt ở khóa học.

## Bổ sung đợt 6 (12/2026) – trang khóa học, thành viên, truy cập

Khóa học có thêm `category` (nhóm chuyên môn, tối đa 150 ký tự) và `semester` (học kỳ, tối đa 40 ký tự) trong `POST /api/courses` và `PUT /api/courses/{id}`; khi sửa, bỏ trống trường nào thì giữ nguyên giá trị cũ. `GET /api/courses` và `GET /api/courses/{id}` trả thêm `category`, `semester`, `lecturerName`, `lastAccessAt` (lần người đang đăng nhập mở khóa học, UTC). Quiz có `topicId` (null = mục Chung); `POST /api/quizzes` nhận thêm `topicId`.

| Method | Endpoint | Quyền | Contract |
|---|---|---|---|
| POST | `/api/courses/{id}/access` | Member | Ghi lần mở khóa học, tối đa một lần mỗi phút; 204 |
| GET | `/api/courses/{id}/participants` | Member | `{courseId, fullDetails, participants:[{userId, fullName, role, isMe, username?, email?, enrolledAt?, lastAccessAt?, isLocked?}]}`. Giảng viên chủ khóa/Admin: `fullDetails=true`, đủ trường; sinh viên: chỉ họ tên, vai trò, không thấy tài khoản bị khóa |
| DELETE | `/api/courses/{id}/topics/{topicId}` | Owner | Xóa chủ đề rỗng, đánh lại thứ tự; 409 khi còn học liệu, câu hỏi, bài tập, Quiz hoặc liên kết |
| PUT | `/api/quizzes/{id}/topic` | Owner | `{topicId}` (null = Chung); chủ đề phải cùng khóa học |

Sao chép khóa học giữ Quiz trong đúng chủ đề tương ứng của khóa đích.

### Quản trị hệ thống (đợt 6)

| Method | Endpoint | Quyền | Contract |
|---|---|---|---|
| GET | `/api/admin/overview` | Admin | Số tài khoản theo vai trò, khóa/đang phải đổi mật khẩu, khóa học đang mở/ẩn/thùng rác, lượt ghi danh, người dùng hoạt động 7 ngày (đăng nhập hoặc vào khóa học), lượt đăng nhập thành công/thất bại theo ngày, 8 thao tác gần nhất |
| GET | `/api/admin/audit?actor=&action=&from=&to=&page=&pageSize=` | Admin | Nhật ký: `action` là mã (`Login.Failed`) hoặc nhóm (`Login`, `User`, `Course`, `Enrollment`, `Category`, `Password`); `from`/`to` là ngày UTC, `to` tính hết ngày; trả `{total, page, pageSize, items, actions}` |
| PUT | `/api/admin/users/{id}` | Admin | `{fullName, email?, role}`; vai trò chỉ đổi giữa Student và Lecturer, không tự đổi vai trò của mình; 409 khi giảng viên còn phụ trách khóa học hoặc sinh viên còn ghi danh; đổi vai trò thu hồi phiên cũ |
| POST | `/api/admin/users/bulk` | Admin | `{userIds:[≤200], action:"lock"\|"unlock"\|"reset-password"}`; bỏ qua tài khoản của chính mình; trả từng dòng `{userId, username, status: Done\|Skipped\|NotFound, message, temporaryPassword?}` |
| GET | `/api/admin/users/export?search=&role=&isLocked=` | Admin | CSV UTF-8 (có BOM), không có mật khẩu |
| POST | `/api/admin/users` | Admin | Thêm `mustChangePassword?`: mặc định bắt đổi khi hệ thống sinh mật khẩu tạm, không bắt khi admin tự đặt; đặt lại mật khẩu luôn bắt đổi |
| GET | `/api/admin/courses?search=&category=&state=active\|visible\|hidden\|deleted\|all` | Admin | Khóa học toàn hệ thống kèm giảng viên, số học viên, `isHidden`, `deletedAt` |
| POST | `/api/admin/courses` | Admin | `{code, title, lecturerId, description?, category?, semester?, isHidden?}`; người phụ trách phải là giảng viên đang hoạt động |
| PUT | `/api/admin/courses/{id}` | Admin | `{title, lecturerId, description?, category?, semester?}`; đổi `lecturerId` = chuyển khóa học cho giảng viên khác |
| PUT | `/api/admin/courses/{id}/visibility` | Admin | `{isHidden}`; khóa ẩn: sinh viên không thấy, không vào và không tự ghi danh được (403) |
| POST | `/api/admin/courses/{id}/delete` | Admin | `{confirmCode}` phải trùng mã khóa học; xóa mềm vào thùng rác, mọi người khác không thấy (404); 204 |
| POST | `/api/admin/courses/{id}/restore` | Admin | Khôi phục khóa trong thùng rác, ghi danh và dữ liệu giữ nguyên |
| GET/POST | `/api/admin/courses/{id}/students`, `/api/admin/courses/{id}/enrollments` | Admin | Xem học viên; ghi danh theo danh sách `{identifiers}` (cùng quy tắc ghi danh của giảng viên) |
| DELETE | `/api/admin/courses/{id}/enrollments/{studentId}` | Admin | Gỡ ghi danh, giữ bài nộp và điểm cũ |
| GET | `/api/course-categories` | Đã đăng nhập | Danh mục nhóm chuyên môn `{id, name, description, sortOrder, courseCount}` |
| POST/PUT/DELETE | `/api/course-categories[/{id}]` | Admin | `{name, description?, sortOrder?}`; đổi tên cập nhật khóa học đang dùng tên cũ; 409 khi xóa nhóm còn khóa học |

- Khi danh mục có ít nhất một nhóm, `category` lúc tạo/sửa khóa học phải nằm trong danh mục (400 nếu không); danh mục trống thì vẫn gõ tự do. Giảng viên vẫn tự tạo khóa học như trước.
- Đăng nhập (`POST /api/auth/login`) và `GET /api/auth/me` trả `mustChangePassword`. Khi cờ này bật, mọi API khác trả 403 `{error, code:"PasswordChangeRequired"}` cho tới khi gọi `POST /api/auth/change-password`.
- Nhật ký ghi đăng nhập thành công/thất bại (kể cả tên đăng nhập không tồn tại, không ghi mật khẩu), đổi mật khẩu và mọi thao tác quản trị ở trên.

## Bổ sung đợt 7 (29/12/2026) – rà soát

- Quiz và bài tập thuộc chủ đề ẩn hoặc đang khóa: không có trong danh sách, lịch và thông báo của sinh viên; mở trực tiếp trả 403. Lượt đang làm khi chủ đề đóng vẫn nộp được.
- `PUT /api/courses/{id}/topics/{topicId}/settings` và `PUT /api/quizzes/{id}/topic` trả 400 nếu Quiz điều kiện nằm trong chính chủ đề mà nó mở khóa.
- Email không trùng giữa các tài khoản (409, không phân biệt hoa thường); dòng trùng email khi nhập danh sách trả `Exists`.
- `GET /api/admin/audit`: `from`, `to` là ngày Việt Nam. Thống kê đăng nhập 7 ngày cũng theo ngày Việt Nam.
- Trọng số mặc định của sổ điểm luôn cộng đúng 100%, cột cuối nhận phần lẻ.

## HTTP errors

| Status | Trường hợp |
|---|---|
| 400 | Input/state không hợp lệ, file sai định dạng, tài liệu vượt kế hoạch, option/Topic sai phạm vi |
| 401 | Thiếu/sai/hết hạn JWT, tài khoản khóa hoặc security version/role không còn khớp |
| 403 | Sai role/owner/member, xem kết quả người khác |
| 404 | Resource/file không tồn tại, JoinCode sai, Quiz Draft không khả dụng, học liệu xóa mềm |
| 409 | Dữ liệu duy nhất trùng, state/concurrency conflict, nộp lại Attempt |
| 413 | Request vượt trần máy chủ |
| 415 | Content-Type không được endpoint hỗ trợ |
| 422 | AI JSON/câu hỏi sai hoặc không có câu hợp lệ |
| 429 | API local rate limit hoặc Google quota/rate limit |
| 500 | Lỗi bất ngờ đã làm sạch, có traceId |
| 502 | Gemini request/auth/model/network/response lỗi |
| 503 | AI chưa cấu hình, hết budget, Google 500/503 hoặc storage/readiness không khả dụng |
| 504 | Gemini/deadline timeout |

Business/auth errors: `{"error":"Sinh viên đã nộp Quiz này"}`. Model validation thêm `errors`, không phản chiếu giá trị input. Rate limit local có `Retry-After: 60`; Google hint dùng nội bộ adapter, không cam kết header tương ứng ra API. Response 204 và readiness 503 không có JSON body.

Không ghi token/password/key khi thử API. [VERIFICATION](VERIFICATION.md) phân biệt kiểm thử HTTP/offline, Gemini live và môi trường chưa được xác minh.
