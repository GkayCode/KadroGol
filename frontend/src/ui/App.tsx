import { lazy, Suspense, useEffect } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { Account } from './Account';
import { Landing } from './Public';
import { roleLinks } from './roleLinks';

const Shell = lazy(() => import('./Shell'));
const landingTitle = document.title;
const landingTags = document.head.querySelectorAll('link[rel="canonical"], meta[name="description"], meta[property^="og:"], script[type="application/ld+json"]');

function usePageMetadata() {
  const { pathname } = useLocation();
  useEffect(() => {
    const landing = pathname === '/';
    const robots = document.querySelector<HTMLMetaElement>('meta[name="robots"]');
    if (robots) robots.content = landing ? 'max-image-preview:large' : 'noindex';
    document.title = landing ? landingTitle
      : pathname === '/giris' ? 'Giriş Yap | KadroGol'
      : pathname === '/kayit' ? 'Kayıt Ol | KadroGol' : 'Panel | KadroGol';
    landingTags.forEach(tag => {
      if (!landing) tag.remove();
      else if (!tag.isConnected) document.head.append(tag);
    });
  }, [pathname]);
}

export function App() {
  usePageMetadata();
  const { user, restoring, restoreError, logout } = useAuth();
  const home = user ? roleLinks[user.role][0][1] : null;
  if (restoring) return <p role="status">Oturum kontrol ediliyor…</p>;
  if (restoreError) return <main className="kg recovery"><p role="alert">{restoreError}</p>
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
