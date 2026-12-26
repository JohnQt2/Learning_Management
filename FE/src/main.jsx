import React, { useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { api } from './api.js';
import { AuthPage, Profile } from './pages/Account.jsx';
import { AdminPage } from './pages/Admin.jsx';
import { AdminAccounts, AiUsage } from './pages/AdminTools.jsx';
import { NotificationBell } from './pages/Notifications.jsx';
import { CourseWorkspace } from './pages/Courses.jsx';
import { LecturerDashboard, StudentDashboard } from './pages/Dashboard.jsx';
import { StudentHistory, Recommendations } from './pages/Results.jsx';
import { LoadState, Notice, Tag, useAction, useLoad } from './shared.jsx';
import { buildRoute, parseRoute, ROLES, routeForRole, sessionExpiry } from './utils.js';
import './styles.css';

function readSession() {
  try {
    const saved = JSON.parse(sessionStorage.getItem('lms-session') || 'null');
    if (!saved?.accessToken || !ROLES[saved.role] || sessionExpiry(saved) <= Date.now()) {
      sessionStorage.removeItem('lms-session');
      return null;
    }
    return saved;
  } catch {
    return null;
  }
}

function App() {
  const [session, setSession] = useState(readSession);
  const [notice, setNotice] = useState('');
  function signIn(data) {
    sessionStorage.setItem('lms-session', JSON.stringify(data));
    setNotice('');
    setSession(data);
  }
  function signOut(message = 'Bạn đã đăng xuất.') {
    sessionStorage.removeItem('lms-session');
    setSession(null);
    setNotice(message);
  }
  useEffect(() => {
    if (!session) return;
    const unauthorized = event => {
      if (event.detail.token === session.accessToken)
        signOut('Phiên đăng nhập đã hết hạn hoặc bị thu hồi. Vui lòng đăng nhập lại.');
    };
    window.addEventListener('lms-unauthorized', unauthorized);
    const timeout = setTimeout(
      () => signOut('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'),
      Math.max(0, sessionExpiry(session) - Date.now())
    );
    return () => {
      clearTimeout(timeout);
      window.removeEventListener('lms-unauthorized', unauthorized);
    };
  }, [session]);

  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand">
          <div className="logo">L</div>
          <div>
            <strong>
              LMS<span>AI</span>
            </strong>
            <small>HỌC TẬP VÀ KẾT NỐI</small>
          </div>
        </div>
        <div className="topright">Nền tảng quản lý học tập</div>
      </header>
      <main className="container">
        {!session ? (
          <>
            <div className="intro">
              <div>
                <div className="eyebrow">LEARNING MANAGEMENT SYSTEM</div>
                <h1>Chào mừng đến với LMS-AI</h1>
                <p>Khóa học, học liệu và bài kiểm tra trong cùng một không gian.</p>
              </div>
            </div>
            <Notice message={notice} />
            <AuthPage onSignIn={signIn} />
          </>
        ) : (
          <Authenticated key={session.accessToken} session={session} signOut={signOut} />
        )}
        <footer>
          <span>LMS-AI · Hệ thống quản lý học tập</span>
          <span>Gợi ý ôn tập theo kết quả thực tế</span>
        </footer>
      </main>
    </div>
  );
}

function Authenticated({ session, signOut }) {
  const { accessToken: token, role } = session;
  const profile = useLoad(signal => api('/api/auth/me', { token, signal }), [token]);
  const initialRoute = routeForRole(parseRoute(window.location.hash), role);
  const [view, setView] = useState(initialRoute.view);
  const [courseTarget, setCourseTarget] = useState({
    id: initialRoute.courseId,
    tab: initialRoute.tab || 'content',
    version: 0,
  });
  const lastHash = useRef('');
  const [adminVersion, setAdminVersion] = useState(0);
  function writeHash(route) {
    const hash = buildRoute(route);
    lastHash.current = hash;
    if (window.location.hash !== hash) window.location.hash = hash;
  }
  function navigate(nextView) {
    setView(nextView);
    writeHash({ view: nextView });
  }
  function openCourse(id, tab = 'content') {
    setCourseTarget(previous => ({ id: String(id), tab, version: previous.version + 1 }));
    setView('courses');
    writeHash({ view: 'courses', courseId: String(id), tab });
  }
  useEffect(() => {
    writeHash({ view: initialRoute.view, courseId: initialRoute.courseId, tab: initialRoute.tab });
    // Nút Back/Forward hoặc dán link: chỉ xử lý khi hash do người dùng đổi, không phải do ứng dụng vừa ghi.
    function onHashChange() {
      if (window.location.hash === lastHash.current) return;
      const route = routeForRole(parseRoute(window.location.hash), role);
      lastHash.current = buildRoute(route);
      setView(route.view);
      if (route.view === 'courses')
        setCourseTarget(previous => ({
          id: route.courseId,
          tab: route.tab || 'content',
          version: previous.version + 1,
        }));
    }
    window.addEventListener('hashchange', onHashChange);
    return () => window.removeEventListener('hashchange', onHashChange);
  }, [role]);
  const action = useAction();
  async function logout() {
    await action.run(async () => {
      try {
        await api('/api/auth/logout', { token, method: 'POST' });
        signOut();
      } catch {
        signOut(
          'Đã đăng xuất trên thiết bị này. Không xác nhận được việc kết thúc phiên trên máy chủ do lỗi kết nối hoặc phiên đã hết hạn.'
        );
      }
    });
  }
  return (
    <LoadState resource={profile}>
      {profile.data && (
        <>
          <div className="intro">
            <div>
              <div className="eyebrow">KHÔNG GIAN {ROLES[role].toUpperCase()}</div>
              <h1>Xin chào, {profile.data.fullName || session.displayName}</h1>
              <p>
                {profile.data.username} <Tag>{ROLES[role]}</Tag>
              </p>
            </div>
            <div className="actions">
              {role !== 'Admin' && <NotificationBell token={token} onOpenCourse={openCourse} />}
              <button className="btn outline" onClick={logout} disabled={action.busy}>
                Đăng xuất
              </button>
            </div>
          </div>
          <Notice {...action} />
          <nav className="main-nav" aria-label="Điều hướng chính">
            {(role === 'Admin'
              ? [['admin', 'Quản lý tài khoản']]
              : [
                  ['dashboard', 'Tổng quan'],
                  ['courses', 'Khóa học'],
                  ...(role === 'Student'
                    ? [
                        ['history', 'Lịch sử bài làm'],
                        ['recommendations', 'Gợi ý ôn tập'],
                      ]
                    : []),
                ]
            )
              .concat([['profile', 'Tài khoản']])
              .map(([key, label]) => (
                <button
                  key={key}
                  className={`nav-button ${view === key ? 'active' : ''}`}
                  onClick={() => {
                    navigate(key);
                    if (key === 'profile') profile.reload();
                  }}
                  aria-current={view === key ? 'page' : undefined}
                >
                  {label}
                </button>
              ))}
          </nav>
          {view === 'profile' && (
            <Profile profile={profile.data} token={token} signOut={signOut} onSaved={profile.reload} />
          )}
          {view === 'admin' && role === 'Admin' && (
            <>
              <AdminAccounts token={token} onChange={() => setAdminVersion(v => v + 1)} />
              <AdminPage key={adminVersion} token={token} actorId={session.userId} />
              <AiUsage token={token} />
            </>
          )}
          {view === 'dashboard' && role === 'Student' && (
            <StudentDashboard token={token} onOpenCourse={openCourse} />
          )}
          {view === 'dashboard' && role === 'Lecturer' && (
            <LecturerDashboard token={token} onOpenCourse={openCourse} />
          )}
          {view === 'courses' && role !== 'Admin' && (
            <CourseWorkspace
              key={courseTarget.version}
              token={token}
              role={role}
              initialCourseId={courseTarget.id}
              initialTab={courseTarget.tab}
              onRouteChange={(courseId, tab) => writeHash({ view: 'courses', courseId, tab })}
            />
          )}
          {view === 'history' && role === 'Student' && <StudentHistory token={token} />}
          {view === 'recommendations' && role === 'Student' && <Recommendations token={token} />}
        </>
      )}
    </LoadState>
  );
}

createRoot(document.getElementById('root')).render(<App />);
