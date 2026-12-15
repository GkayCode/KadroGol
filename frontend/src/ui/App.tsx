import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { Account } from './Account';
import { Landing } from './Public';
import { roleLinks } from './roleLinks';

const Shell = lazy(() => import('./Shell'));

export function App() {
  const { user, restoring, restoreError, logout } = useAuth();
  const home = user ? roleLinks[user.role][0][1] : null;
  if (restoring) return <p role="status">Oturum kontrol ediliyor…</p>;
  if (restoreError) return <main className="kt recovery"><p role="alert">{restoreError}</p>
    <button onClick={() => window.location.reload()}>Tekrar dene</button>
    <button onClick={logout}>Çıkış yap</button></main>;
  return <Routes>
    <Route path="/" element={<Landing home={home} />} />
    <Route path="/giris" element={home ? <Navigate to={home} replace /> : <Account key="login" />} />
    <Route path="/kayit" element={home ? <Navigate to={home} replace /> : <Account key="register" signup />} />
    <Route path="/login" element={<Navigate to="/giris" replace />} />
    <Route path="/register" element={<Navigate to="/kayit" replace />} />
    <Route path="/pitches" element={<Navigate to="/isletme" replace />} />
    <Route path="/*" element={user ? <Suspense fallback={<p role="status">Panel yükleniyor…</p>}><Shell /></Suspense> : <Navigate to="/giris" replace />} />
  </Routes>;
}
