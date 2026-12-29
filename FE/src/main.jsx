import React, { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { api } from './api.js';
import { AuthPage, ForcePasswordChange, Profile } from './pages/Account.jsx';
import { AdminConsole } from './pages/AdminConsole.jsx';
import { NotificationBell } from './pages/Notifications.jsx';
import { CourseHome } from './pages/CourseHome.jsx';
import { DashboardPage, MyCoursesPage, SiteHome } from './pages/Home.jsx';
import { StudentHistory, Recommendations } from './pages/Results.jsx';
import { LoadState, Notice, useAction, useLoad } from './shared.jsx';
import { buildRoute, parseRoute, ROLES, routeForRole, sessionExpiry } from './utils.js';
import { initials } from './ui/pattern.js';
import './styles.css';
import '@fontsource/be-vietnam-pro/400.css';
import '@fontsource/be-vietnam-pro/500.css';
import '@fontsource/be-vietnam-pro/600.css';
import '@fontsource/be-vietnam-pro/700.css';
import './theme.css';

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

function Brand() {
  return (
    <a className="brand" href="#/">
      <svg className="brand-mark" viewBox="0 0 32 32" aria-hidden="true">
        <rect x="1" y="1" width="30" height="30" rx="6" />
        <path d="M8 24V8l16 16z" />
        <path d="M12 20v-3.5l3.5 3.5z" />
      </svg>
      <span>
        LMS-AI
        <small>Học tập &amp; giảng dạy</small>
      </span>
    </a>
  );
}

const ICONS = {
  dashboard: 'M4 13h7V4H4zM13 20h7v-9h-7zM13 4v5h7V4zM4 20h7v-5H4z',
  courses:
    'M4 5.5A1.5 1.5 0 0 1 5.5 4H11v16H5.5A1.5 1.5 0 0 1 4 18.5zM13 4h5.5A1.5 1.5 0 0 1 20 5.5v13a1.5 1.5 0 0 1-1.5 1.5H13z',
  home: 'M4 6h16M4 12h16M4 18h10',
  history: 'M12 7v5l3 2M4 12a8 8 0 1 0 2.3-5.7M4 4v4h4',
  recommendations: 'M12 3l2.5 5.5L20 9l-4 4 1 6-5-3-5 3 1-6-4-4 5.5-.5z',
  admin: 'M12 3l7 3v6c0 4-3 7-7 9-4-2-7-5-7-9V6z',
};

function NavIcon({ name }) {
  return (
    <svg
      viewBox="0 0 24 24"
      width="20"
      height="20"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d={ICONS[name]} />
    </svg>
  );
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

  if (!session)
    return (
      <div className="shell">
        <main className="login-page">
          <Brand />
          <Notice message={notice} />
          <AuthPage onSignIn={signIn} />
        </main>
      </div>
    );
  return <Authenticated key={session.accessToken} session={session} signOut={signOut} />;
}

function UserMenu({ profile, role, onNavigate, onLogout, busy }) {
  const [open, setOpen] = useState(false);
  const pick = view => () => {
    setOpen(false);
    onNavigate(view);
  };
  return (
    <div
      className="dropdown user-menu"
      onBlur={event => !event.currentTarget.contains(event.relatedTarget) && setOpen(false)}
    >
      <button
        className="user-toggle"
        aria-expanded={open}
        aria-label="Menu người dùng"
        onClick={() => setOpen(!open)}
      >
        <span className="avatar" aria-hidden="true">
          {initials(profile.fullName)}
        </span>
        <span className="user-name">
          {profile.fullName}
          <small>{ROLES[role]}</small>
        </span>
      </button>
      {open && (
        <div className="dropdown-menu up" role="menu">
          <div className="menu-header">
            <b>{profile.fullName}</b>
            <small>
              {profile.username} · {ROLES[role]}
            </small>
          </div>
          <button role="menuitem" onClick={pick('profile')}>
            Hồ sơ
          </button>
          <hr />
          <button role="menuitem" disabled={busy} onClick={onLogout}>
            Đăng xuất
          </button>
        </div>
      )}
    </div>
  );
}

function Authenticated({ session, signOut }) {
  const { accessToken: token, role } = session;
  const profile = useLoad(signal => api('/api/auth/me', { token, signal }), [token]);
  const [route, setRoute] = useState(() => routeForRole(parseRoute(window.location.hash), role));
  function go(next) {
    const target = routeForRole(next, role);
    const hash = buildRoute(target);
    setRoute(target);
    if (window.location.hash !== hash) window.history.pushState(null, '', hash);
    window.scrollTo({ top: 0 });
  }
  useEffect(() => {
    window.history.replaceState(null, '', buildRoute(route));
    // Nút Back/Forward hoặc dán link: đọc lại đường dẫn.
    const sync = () => setRoute(routeForRole(parseRoute(window.location.hash), role));
    window.addEventListener('popstate', sync);
    window.addEventListener('hashchange', sync);
    return () => {
      window.removeEventListener('popstate', sync);
      window.removeEventListener('hashchange', sync);
    };
  }, [role]);
  const openCourse = (id, tab = 'content') => go({ view: 'courses', courseId: String(id), tab });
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
  const navItems =
    role === 'Admin'
      ? [
          ['admin', 'Quản trị'],
          ['home', 'Danh mục khóa học'],
        ]
      : [
          ['dashboard', 'Tổng quan'],
          ['courses', 'Khóa học'],
          ['home', 'Danh mục khóa học'],
          ...(role === 'Student'
            ? [
                ['history', 'Lịch sử bài làm'],
                ['recommendations', 'Gợi ý ôn tập'],
              ]
            : []),
        ];
  const inCourse = route.view === 'courses' && route.courseId;
  if (profile.data?.mustChangePassword)
    return (
      <div className="shell">
        <main className="login-page">
          <Brand />
          <ForcePasswordChange profile={profile.data} token={token} signOut={signOut} />
        </main>
      </div>
    );
  return (
    <div className="shell app">
      <aside className="rail" aria-label="Điều hướng chính">
        <Brand />
        <nav className="rail-nav">
          {navItems.map(([key, label]) => (
            <a
              key={key}
              href={buildRoute({ view: key })}
              className={route.view === key ? 'active' : ''}
              aria-current={route.view === key ? 'page' : undefined}
              onClick={event => {
                event.preventDefault();
                go({ view: key });
              }}
            >
              <NavIcon name={key} />
              <span>{label}</span>
            </a>
          ))}
        </nav>
        <div className="rail-foot">
          {role !== 'Admin' && profile.data && <NotificationBell token={token} onOpenCourse={openCourse} />}
          {profile.data && (
            <UserMenu
              profile={profile.data}
              role={role}
              busy={action.busy}
              onNavigate={view => {
                go({ view });
                if (view === 'profile') profile.reload();
              }}
              onLogout={logout}
            />
          )}
        </div>
      </aside>
      <main className={inCourse ? 'main main-course' : 'main'}>
        <Notice {...action} />
        <LoadState resource={profile}>
          {profile.data && (
            <>
              {route.view === 'home' && <SiteHome token={token} role={role} onOpenCourse={openCourse} />}
              {route.view === 'dashboard' && (
                <DashboardPage token={token} role={role} profile={profile.data} onOpenCourse={openCourse} />
              )}
              {route.view === 'courses' && !route.courseId && (
                <MyCoursesPage token={token} role={role} profile={profile.data} onOpenCourse={openCourse} />
              )}
              {inCourse && (
                <CourseHome
                  key={route.courseId}
                  token={token}
                  role={role}
                  courseId={route.courseId}
                  route={route}
                  onRoute={(tab, activity) =>
                    go({ view: 'courses', courseId: route.courseId, tab, activity })
                  }
                />
              )}
              {route.view === 'profile' && (
                <div className="page">
                  <h2 className="page-title">Hồ sơ</h2>
                  <Profile profile={profile.data} token={token} signOut={signOut} onSaved={profile.reload} />
                </div>
              )}
              {route.view === 'admin' && role === 'Admin' && (
                <AdminConsole
                  token={token}
                  actorId={profile.data.userId}
                  section={route.tab}
                  onSection={tab => go({ view: 'admin', tab })}
                  onOpenCourse={id => openCourse(id)}
                />
              )}
              {route.view === 'history' && role === 'Student' && (
                <div className="page">
                  <h2 className="page-title">Lịch sử bài làm</h2>
                  <StudentHistory token={token} />
                </div>
              )}
              {route.view === 'recommendations' && role === 'Student' && (
                <div className="page">
                  <h2 className="page-title">Gợi ý ôn tập</h2>
                  <Recommendations token={token} />
                </div>
              )}
            </>
          )}
        </LoadState>
      </main>
    </div>
  );
}

createRoot(document.getElementById('root')).render(<App />);
