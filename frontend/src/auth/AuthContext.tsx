import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import axios from 'axios';
import { authService, dataService, storedToken, type SessionUser } from '../services/api';

interface AuthContextValue {
  user: SessionUser | null;
  restoring: boolean;
  restoreError: string;
  login: (email: string, password: string, remember: boolean) => Promise<void>;
  logout: () => void;
}
const AuthContext = createContext<AuthContextValue | null>(null);
const tokenKey = 'kadrotamam.token';
const expiryKey = 'kadrotamam.expiresAt';

function clearSession() {
  for (const storage of [localStorage, sessionStorage]) {
    storage.removeItem(tokenKey);
    storage.removeItem(expiryKey);
    storage.removeItem('kadrotamam.user');
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<SessionUser | null>(null);
  const [restoring, setRestoring] = useState(() => Boolean(storedToken()));
  const [restoreError, setRestoreError] = useState('');
  const logout = useCallback(() => {
    clearSession();
    setUser(null);
    setRestoreError('');
    setRestoring(false);
  }, []);

  useEffect(() => {
    let active = true;
    const token = storedToken();
    function sync(event: StorageEvent) {
      if (event.key === tokenKey && !sessionStorage.getItem(tokenKey)) window.location.reload();
    }
    window.addEventListener('storage', sync);
    window.addEventListener('kadrotamam:unauthorized', logout);
    if (token) dataService.me().then(account => {
      if (active && token === storedToken()) setUser(account);
    }).catch((error: unknown) => {
      if (!active || token !== storedToken()) return;
      if (axios.isAxiosError(error) && [401, 403, 404].includes(error.response?.status ?? 0)) logout();
      else setRestoreError('Oturum doğrulanamadı. Bağlantınızı kontrol edin.');
    }).finally(() => { if (active) setRestoring(false); });
    return () => {
      active = false;
      window.removeEventListener('storage', sync);
      window.removeEventListener('kadrotamam:unauthorized', logout);
    };
  }, [logout]);

  useEffect(() => {
    if (!user) return;
    const expiry = sessionStorage.getItem(expiryKey) ?? localStorage.getItem(expiryKey);
    if (!expiry) return;
    const timer = window.setTimeout(logout, Math.max(0, Date.parse(expiry) - Date.now()));
    return () => window.clearTimeout(timer);
  }, [user, logout]);

  async function login(email: string, password: string, remember: boolean) {
    const session = await authService.login(email, password);
    clearSession();
    const storage = remember ? localStorage : sessionStorage;
    storage.setItem(expiryKey, session.expiresAt);
    storage.setItem(tokenKey, session.accessToken);
    setUser(session.user);
  }
  return <AuthContext.Provider value={{ user, restoring, restoreError, login, logout }}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth AuthProvider içinde kullanılmalı.');
  return value;
}
