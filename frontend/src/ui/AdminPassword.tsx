import { useState, type FormEvent } from 'react';
import axios from 'axios';
import { Button } from 'primereact/button';
import { Card } from 'primereact/card';
import { InputText } from 'primereact/inputtext';
import { useAuth } from '../auth/AuthContext';
import { authService } from '../services/api';

function SecretField({ id, label }: { id: string; label: string }) {
  const [visible, setVisible] = useState(false);
  const current = id === 'currentPassword';
  return (
    <div>
      <label htmlFor={id}>{label}</label>
      <div className="p-inputgroup">
        <InputText
          id={id}
          name={id}
          type={visible ? 'text' : 'password'}
          autoComplete={current ? 'current-password' : 'new-password'}
          minLength={current ? undefined : 10}
          maxLength={current ? undefined : 256}
          required
        />
        <Button
          type="button"
          outlined
          icon={visible ? 'pi pi-eye-slash' : 'pi pi-eye'}
          aria-label={label + (visible ? ' alanını gizle' : ' alanını göster')}
          aria-controls={id}
          onClick={() => setVisible(!visible)}
        />
      </div>
    </div>
  );
}

export function AdminPassword() {
  const { user, logout } = useAuth();
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const form = new FormData(event.currentTarget);
    const current = String(form.get('currentPassword') ?? '');
    const next = String(form.get('newPassword') ?? '');
    if (next !== form.get('confirmPassword')) return setError('Yeni şifreler eşleşmiyor.');
    if (current === next) return setError('Yeni şifre mevcut şifreden farklı olmalı.');
    setBusy(true);
    setError('');
    try {
      await authService.changePassword(current, next);
      sessionStorage.setItem('kadrogol.passwordChanged', '1');
      logout();
    } catch (cause) {
      const response = axios.isAxiosError(cause) ? cause.response : undefined;
      if (response?.status === 429 || response?.status === 503) {
        setError('Bir dakika bekleyip tekrar dene.');
      } else {
        setError(typeof response?.data?.message === 'string' ? response.data.message : 'Şifre değiştirilemedi. Bağlantını kontrol et.');
      }
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="page">
      <h1>Şifremi değiştir</h1>
      <Card style={{ maxWidth: '34rem' }}>
        <form className="auth-form" onSubmit={submit}>
          <strong>{user?.email}</strong>
          <input hidden readOnly autoComplete="username" value={user?.email ?? ''} />
          <SecretField id="currentPassword" label="Mevcut şifre" />
          <SecretField id="newPassword" label="Yeni şifre" />
          <SecretField id="confirmPassword" label="Yeni şifre tekrarı" />
          <small>Yeni şifren 10–256 karakter olmalı. Kaydettiğinde tüm cihazlardaki oturumların kapanacak.</small>
          {error && <p className="error" role="alert">{error}</p>}
          <Button type="submit" label="Şifreyi değiştir" icon="pi pi-lock" loading={busy} />
        </form>
      </Card>
    </section>
  );
}
