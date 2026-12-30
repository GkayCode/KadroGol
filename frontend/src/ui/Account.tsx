import { useEffect, useState, type FormEvent } from 'react';
import axios from 'axios';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { authService, dataService, type ProvinceOption, type DistrictOption } from '../services/api';
import { Brand } from './Public';

function PasswordField({ confirm = false, signup }: { confirm?: boolean; signup: boolean }) {
  const [visible, setVisible] = useState(false);
  const name = confirm ? 'confirm' : 'password';
  return <div><label htmlFor={name}>{confirm ? 'Şifre tekrarı' : 'Şifre'}</label>
    <div className="secret"><input required name={name} id={name} type={visible ? 'text' : 'password'}
      autoComplete={signup ? 'new-password' : 'current-password'} minLength={signup ? 10 : undefined}
      placeholder={signup ? 'En az 10 karakter' : 'Şifrenizi girin'} />
      <button type="button" aria-label={(confirm ? 'Şifre tekrarını' : 'Şifreyi') + (visible ? ' gizle' : ' göster')} onClick={() => setVisible(!visible)}>
        <i className={visible ? 'pi pi-eye-slash' : 'pi pi-eye'} />
      </button>
    </div>
  </div>;
}

function LocationFields() {
  const [cities, setCities] = useState<ProvinceOption[]>([]);
  const [city, setCity] = useState('');
  const [districts, setDistricts] = useState<DistrictOption[]>([]);
  const [error, setError] = useState('');
  useEffect(() => {
    let active = true;
    dataService.provinces().then(items => { if (active) setCities(items); })
      .catch(() => { if (active) setError('İller yüklenemedi. Konum bilgilerini daha sonra ekleyebilirsin.'); });
    return () => { active = false; };
  }, []);
  useEffect(() => {
    const province = cities.find(item => item.name === city);
    if (!province) return;
    let active = true;
    dataService.districts(province.id).then(items => { if (active) setDistricts(items); })
      .catch(() => { if (active) setError('İlçeler yüklenemedi. Yeniden il seç veya il seçimini kaldır.'); });
    return () => { active = false; };
  }, [cities, city]);
  return <>{error && <small role="alert">{error}</small>}<div className="pair">
    <label>İl<select name="city" value={city} onChange={e => { setCity(e.target.value); setDistricts([]); setError(''); }}>
      <option value="">İsteğe bağlı</option>{cities.map(item => <option key={item.id}>{item.name}</option>)}
    </select></label>
    <label>İlçe<select name="district" disabled={!city} required={Boolean(city)}>
      <option value="">İlçe seç</option>{districts.map(item => <option key={item.id}>{item.name}</option>)}
    </select></label>
  </div></>;
}

function message(error: unknown) {
  if (axios.isAxiosError<{message?: string; errors?: Record<string,string[]>}>(error)) {
    if (!error.response) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.';
    const { status, data } = error.response;
    if (status === 401) return 'E-posta adresi veya şifre hatalı.';
    if (status === 429) return 'Çok fazla deneme yapıldı. Bir dakika sonra tekrar deneyin.';
    if (data?.message) return data.message;
    if (data?.errors) return Object.values(data.errors).flat().join(' ');
  }
  return 'İşlem tamamlanamadı. Lütfen tekrar deneyin.';
}

export function Account({ signup = false }: { signup?: boolean }) {
  const { login } = useAuth();
  const [params] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const [manager, setManager] = useState(params.get('tur') === 'isletme');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [recipient, setRecipient] = useState('');
  const [seconds, setSeconds] = useState(0);
  useEffect(() => {
    if (!seconds) return;
    const timer = window.setTimeout(() => setSeconds(seconds - 1), 1000);
    return () => window.clearTimeout(timer);
  }, [seconds]);

  async function sendCode(email: string) {
    setError('');
    setBusy(true);
    try {
      await authService.sendCode(email);
      setRecipient(email);
      setSeconds(60);
    } catch (reason) { setError(message(reason)); }
    finally { setBusy(false); }
  }

  const [passwordChanged] = useState(() => !signup && sessionStorage.getItem('kadrogol.passwordChanged') === '1');
  useEffect(() => {
    if (passwordChanged) sessionStorage.removeItem('kadrogol.passwordChanged');
  }, [passwordChanged]);
  const title = recipient ? 'E-postanı doğrula' : signup ? 'Kayıt Ol' : 'Giriş Yap';

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const field = (key: string) => String(values.get(key) ?? '');
    const email = field('email').trim();
    const password = field('password');
    setError('');
    setBusy(true);
    try {
      if (signup) {
        const firstName = field('firstName').trim(), lastName = field('lastName').trim();
        if (!firstName || !lastName) return setError('Adınızı ve soyadınızı girin.');
        if (password !== field('confirm')) return setError('Şifreler eşleşmiyor.');
        if ((!recipient || recipient !== email) && (await authService.registrationOptions()).requireVerification) {
          return await sendCode(email);
        }
        await authService.register({ verificationCode: field('verificationCode') || undefined, firstName, lastName, email, password, role: manager ? 'Manager' : 'Player',
          city: field('city') || undefined, district: field('district') || undefined });
        navigate('/giris', { replace: true, state: { registered: true } });
      } else await login(email, password, values.has('remember'));
    } catch (reason) { setError(message(reason)); }
    finally { setBusy(false); }
  }

  return <main className="kg account">
    <div className="photo" />
    <div className="sheet"><Brand/><h1>{title}</h1>
      {passwordChanged && <p role="status">Şifren değiştirildi. Yeni şifrenle giriş yapabilirsin.</p>}
      {!signup && location.state?.registered && <p role="status">Kayıt başarılı. Şimdi giriş yapabilirsin.</p>}
      <form onSubmit={submit}>
        <div style={{ display: recipient ? 'none' : 'contents' }}>
        {signup && <>
          <div className="types" role="group" aria-label="Hesap türü">
            <button type="button" aria-pressed={!manager} onClick={() => setManager(false)}>Oyuncu</button>
            <button type="button" aria-pressed={manager} onClick={() => setManager(true)}>Halı saha işletmesi</button>
          </div>
          <div className="pair"><label>Ad<input name="firstName" autoComplete="given-name" required /></label>
          <label>Soyad<input name="lastName" autoComplete="family-name" required /></label></div>
          {!manager && <LocationFields />}
        </>}
        <label>E-posta adresi<input name="email" type="email" autoComplete="email" placeholder="ornek@eposta.com" required /></label>
        <PasswordField signup={signup} />
        {signup ? <PasswordField signup confirm /> : <label className="remember"><input type="checkbox" name="remember" /> Beni hatırla</label>}
        </div>
        {recipient && <>
          <p role="status" style={{ overflowWrap: 'anywhere' }}>{recipient} adresine gönderilen 6 haneli kodu gir. Kod 10 dakika geçerli.</p>
          <label>Doğrulama kodu<input autoFocus name="verificationCode" inputMode="numeric" autoComplete="one-time-code"
            pattern="[0-9]{6}" maxLength={6} placeholder="000000" required /></label>
          <div className="verification-actions">
            <button type="button" disabled={busy || seconds > 0} onClick={event => {
              const field = event.currentTarget.form?.elements.namedItem('verificationCode');
              if (field instanceof HTMLInputElement) { field.value = ''; field.focus(); }
              void sendCode(recipient);
            }}>Tekrar gönder{seconds > 0 && ' (' + seconds + ' sn)'}</button>
            <button type="button" disabled={busy} onClick={() => { setRecipient(''); setError(''); }}>E-postayı değiştir</button>
          </div>
        </>}
        {error && <div role="alert">{error}</div>}
        <button className="cta" disabled={busy}>{busy ? 'Lütfen bekleyin…' : recipient ? 'Doğrula ve kaydol' : title} <i className="pi pi-arrow-right" /></button>
      </form>
      <p>{signup ? 'Zaten hesabın var mı?' : 'Henüz hesabın yok mu?'} <Link to={signup ? '/giris' : '/kayit'}>{signup ? 'Giriş Yap' : 'Kayıt Ol'}</Link></p>
    </div>
  </main>;
}
