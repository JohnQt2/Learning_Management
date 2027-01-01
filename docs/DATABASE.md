# Database, migrations và bảo toàn dữ liệu

Bản ngày 29/12/2026 có 29 bảng, 10 migration cho mỗi hệ quản trị; không có mô hình khoa/ngành/lớp hành chính. SQLite dùng local; SQL Server là provider riêng. Đổi `Database:Provider` không chuyển dữ liệu giữa hai DB.

## Bảng và quan hệ

| Bảng | Vai trò/cột đáng chú ý |
|---|---|
| Users | Username duy nhất; PasswordHash, Role, IsLocked, SecurityVersion, MustChangePassword; Email? (ứng dụng chặn trùng), CreatedAt?, LastLoginAt? |
| Courses | Code/JoinCode duy nhất; LecturerId → Users; Title/Description, Category, Semester, IsHidden, DeletedAt? |
| Enrollments | CourseId → Courses, StudentId → Users, EnrolledAt; UNIQUE(CourseId,StudentId) |
| Topics | CourseId → Courses, Name, Summary, SortOrder, IsHidden, AvailableFrom?/AvailableUntil?, RequiredQuizId?/RequiredScore? |
| LearningMaterials | Course/Topic, Title/OriginalFileName, StoragePath nội bộ, ExtractedText, FileFormat/ContentType, SizeBytes?, UploadedById?, UploadedAt?, ExtractionStatus/Message, IsDeleted |
| Questions | Course/Topic/Material?, Content/Explanation, Source/Status, Difficulty?, SourceChunkIndex?/SourceStartCharacter?/SourceEndCharacter?, Type (Single, Multi, TrueFalse), CategoryId? |
| AnswerOptions | QuestionId → Questions, Content, IsCorrect |
| Quizzes | CourseId → Courses, TopicId?, Title/Description, Status/PublishedAt, Revision; OpenAt?/CloseAt?, TimeLimitMinutes?, MaxAttempts, GradingMethod, PassGrade?, trộn câu/đáp án, tùy chọn xem lại |
| QuizQuestions | PK(QuizId,QuestionId), liên kết câu được chọn |
| QuizAttempts | Quiz/Student, AttemptNo, Status, StartedAt, DeadlineAt?, Score decimal(5,2), SubmittedAt; UNIQUE(QuizId,StudentId,AttemptNo) |
| StudentAnswers | Attempt/Question/SelectedOption, SelectedOptionIds (câu nhiều đáp án), IsCorrect do Backend ghi, AiExplanation? |
| MaterialRecommendations | Attempt/Material/Topic, gợi ý tại thời điểm Submit |
| AIGenerationLogs | Material, Status/ErrorMessage/CreatedAt; RequestedQuestionCount?, GeneratedQuestionCount?, ChunkCount?, ProviderRequestCount?, DurationMilliseconds? |
| QuestionCategories | CourseId, Name; UNIQUE(CourseId,Name) |
| Assignments | CourseId, TopicId?, Title/Description, AllowFrom?/DueAt/CutoffAt?, AllowFile/AllowText, MaxFiles/MaxBytes, MaxGrade |
| AssignmentSubmissions | Assignment/Student, Text, Status, Grade?/Feedback/GradedById?; UNIQUE(AssignmentId,StudentId) |
| SubmissionFiles | SubmissionId, OriginalName, StoredName do máy chủ sinh, SizeBytes, ContentType |
| GradeItems | CourseId, SourceType (Quiz/Assignment), SourceId, Weight; UNIQUE(CourseId,SourceType,SourceId) |
| Announcements | CourseId, AuthorId, Title/Body, IsPinned |
| CourseResources | CourseId, TopicId, Kind (Url/Video), Title/Url/Description |
| Notifications | UserId, CourseId?, Type, RefId?, Message, ReadAt? |
| ForumThreads, ForumPosts | Course/Author, Title, Body, IsHidden, LastPostAt |
| CourseAiSettings | CourseId, Feature, Enabled; UNIQUE(CourseId,Feature) |
| MaterialSummaries | MaterialId duy nhất, Summary |
| AiUsageLogs | CourseId?, UserId, Feature, Status, ProviderRequestCount, DurationMilliseconds; không lưu nội dung gửi AI |
| CourseAccesses | UserId, CourseId, LastAccessAt; UNIQUE(UserId,CourseId) |
| CourseCategories | Name duy nhất, Description, SortOrder |
| AuditLogs | At, ActorId?/ActorName, Action, TargetType/TargetId?, Detail |

FK dùng Restrict để giữ lịch sử và tránh multiple cascade paths của SQL Server. Validation Service kiểm tra Course/Topic/Question/option cùng phạm vi; không thêm hàng loạt composite FK làm hỏng legacy. Index/FK do migrations thể hiện chính xác.

Admin xóa Course là xóa mềm (DeletedAt) và khôi phục được. Topic chỉ xóa được khi rỗng. Không có API xóa User. Sinh viên chỉ gỡ được bài nộp của mình khi còn hạn và chưa chấm. DELETE học liệu là xóa mềm: IsDeleted=true, giữ bản ghi và tệp vật lý. List/preview/download/newAI/recommendations không sử dụng học liệu đã xóa; câu hỏi, Quiz và kết quả trước đó còn nguyên.

## Metadata và dữ liệu legacy

Email/CreatedAt của User cũ nullable. Ngày tạo mới được ứng dụng ghi bằng UTC, không dùng ngày migrate để giả ngày tạo tài khoản cũ.

Học liệu cũ có thể chưa biết size/uploader/upload time. Migration giữ null; FileFormat/ContentType mặc định rỗng, ExtractionStatus=Legacy. Học liệu cũ đã có ExtractedText hợp lệ được hiển thị trạng thái trích xuất tương ứng; owner có thể trích xuất lại từ tệp gốc để bổ sung metadata biết được. Re-extract không gán ngày/uploader giả và không ghi đè tệp gốc.

Question/AI log cũ giữ nguồn/dữ liệu đã có; field provenance/độ khó/count mới có thể null. SourceChunkIndex bắt đầu 1; range ký tự bắt đầu 0, cuối không bao gồm, đơn vị UTF-16 trên văn bản trích xuất lúc sinh. Không có bảng snapshot toàn bộ nguồn riêng cho mỗi generation; nguồn truy theo Material và tệp gốc được giữ.

## Mười migration cho mỗi provider

`SqliteLmsDbContext` và `SqlServerLmsDbContext` cùng model `LmsDbContext` nhưng có snapshot/migration riêng trong `Infrastructure/Persistence/Migrations/Sqlite` và `SqlServer`.

| Thứ tự | Tên | Thay đổi |
|---|---|---|
| 1 | InitialBaseline | 13 bảng theo schema EnsureCreated legacy |
| 2 | AccountSecurityAndQuizDescription | Users.SecurityVersion default 0; Quizzes.Description default rỗng |
| 3 | UserProfileMetadata | Users.Email, CreatedAt nullable |
| 4 | MaterialExtractionMetadata | Metadata/status của học liệu; IsDeleted default false, uploader FK nullable |
| 5 | AiGenerationProvenance | Question difficulty/chunk/range và số liệu vận hành generation log nullable |
| 6 | QuizRevision | Quizzes.Revision default 0, concurrency guard cho thay đổi Draft/publish |
| 7 | MoodleParityDot4 | Cấu hình Quiz, nhiều lượt làm; Assignments, AssignmentSubmissions, SubmissionFiles, GradeItems, Announcements, CourseResources |
| 8 | MoodleFullDot5 | Loại câu hỏi, giới hạn chủ đề; QuestionCategories, Notifications, ForumThreads/Posts, CourseAiSettings, MaterialSummaries, AiUsageLogs |
| 9 | HuceLmsUiDot6 | Course.Category/Semester, Quiz.TopicId; CourseAccesses |
| 10 | AdminConsoleDot6 | Course.IsHidden/DeletedAt, User.MustChangePassword/LastLoginAt; CourseCategories, AuditLogs |

Các migration mới bổ sung cột/FK/index theo provider, không chủ động xóa hàng nghiệp vụ. SQLite có thể phải rebuild bảng để áp dụng FK/cột; vì vậy không suy diễn an toàn chỉ từ tên ADD COLUMN: luôn kiểm tra bản sao và dữ liệu sau migrate.

Migration ID từng provider có timestamp khác nhau. Trạng thái hiện tại của DB local và backup thực tế xem [VERIFICATION](VERIFICATION.md); có source migration không đồng nghĩa nó đã được áp dụng vào mọi database.

Database đang dùng ở mức 6 migration (bản tháng 10) nâng thẳng lên 10 khi khởi động ở Development hoặc bằng `--migrate-only`; dữ liệu cũ giữ nguyên, trường mới nhận giá trị mặc định.

## Tính nhất quán và thống kê

- Unique index bảo vệ enrollment và submission, kể cả hai request đồng thời; request thua trả 409.
- Submit lưu Attempt, StudentAnswers và MaterialRecommendations trong một transaction; không nhận score/isCorrect từ client.
- Question.Status là concurrency token; Draft edit chạm parent để chống sửa sau approve.
- Quiz.Status và Revision là concurrency token; Update/Publish tăng Revision để chặn stale request làm mất lựa chọn hoặc phát hành sai bộ câu hỏi.
- Material.IsDeleted là concurrency token. Sinh AI chỉ commit sau toàn bộ đoạn; nếu học liệu bị xóa trong lúc gọi provider thì transaction bị từ chối.
- User.SecurityVersion là concurrency token và được đối chiếu với JWT mỗi request. Logout/đổi mật khẩu/lock thay đổi version.
- Approved Question/Published Quiz không sửa nội dung qua API, giữ đáp án và kết quả lịch sử.
- Dashboard/statistics chỉ tính bài Submitted và người hiện ghi danh. Tiến độ dùng Quiz Published, điểm thiếu trả null, zero thật vẫn là 0.
- Topic yếu theo tỷ lệ đúng dưới 60%; gợi ý tối đa 2 học liệu hoạt động/Topic, ghi rõ RuleBased/reason. Lịch sử MyAttempts/CourseAttempts vẫn giữ kết quả cũ sau khi enrollment bị gỡ.

## Nâng cấp database có history

DatabaseBootstrap kiểm tra DB có bảng nhưng chưa có migration history và từ chối trước migration. DB đã có history hoặc DB mới dùng EF migrations bình thường.

Công cụ `scripts/verify_legacy_upgrade.py` kiểm tra việc nâng cấp trên bản sao; CI chạy công cụ này ở mỗi PR. Kết quả gần nhất ở [VERIFICATION](VERIFICATION.md).

Từ gốc dự án, sau khi build Release:

```powershell
python scripts/verify_legacy_upgrade.py --database BE/Services/Core/LMS.Core.API/lms-ai.sqlite --configuration Release
```

Công cụ dùng bản sao tạm, gọi API `--migrate-only` và đối chiếu dữ liệu cũ. Không truyền --database sẽ dựng fixture legacy. Thêm test công cụ bằng:

```powershell
python -m unittest discover -s scripts -p "test_*.py" -v
```

Trước áp dụng thật: dừng writer, backup SQLite nhất quán cùng Uploads, thử copy upgrade, rồi chạy migration rõ ràng bằng connection runtime. [Lệnh đầy đủ](../DEPLOYMENT.md).

## Nhận schema EnsureCreated cũ

`scripts/baseline_sqlite.py` mặc định mở chỉ đọc, so sánh chính xác DDL/table/index/collation/hidden columns/FK, integrity và dữ liệu orphan. Chỉ với baseline legacy đúng mới chấp nhận `--apply`: khóa ghi, tạo SQLite backup rồi ghi migration history cho schema đã tồn tại. Không chạy lại CREATE TABLE.

Schema tùy chỉnh/view/trigger/history lạ bị từ chối; không ép nhận baseline hoặc xóa DB. SQL Server legacy cần quy trình baseline manual được DBA review. [Biên bản xử lý startup cũ](archive/2026-10-29/STARTUP_DATABASE_FIX.md) là lịch sử trước bản nâng cấp này.

## SQL Server và rollback

`docs/sqlserver-migrations.sql` là script idempotent từ bộ migrations SQL Server. Provider snapshots/build/script đã được kiểm tra; SQL Server runtime chưa được chạy vì Docker daemon chưa hoạt động trong môi trường hiện tại. Cần thử create/migrate/upgrade/query/restore trên SQL Server thật trước nghiệm thu provider này.

Design factory chỉ phục vụ scaffold/script; runtime dùng connection môi trường qua API. Không sử dụng factory connection để ngầm update DB đích. Ngoài Development, AutoMigrate không tự chạy; migration được áp dụng chủ động trước start.

Down xóa cột mới và có thể mất dữ liệu. Rollback DB có dữ liệu cần dùng backup DB/Uploads khớp binary, không sửa migration history tùy tiện.
