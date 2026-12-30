import { useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, NavLink, useLocation } from 'react-router-dom';
import { Sidebar } from 'primereact/sidebar';
import { InputSwitch } from 'primereact/inputswitch';
import { PrimeReactContext } from 'primereact/api';
import { Button } from 'primereact/button';
import { Ripple } from 'primereact/ripple';
import { useAuth } from '../../auth/AuthContext';
import type { SessionUser } from '../../services/api';
import { roleLinks } from '../roleLinks';
import './layout.scss';

const icons: Record<string, string> = {
  '/app': 'home',
  '/community': 'users',
  '/matches': 'search',
  '/organize': 'calendar-plus',
  '/requests': 'bell',
  '/profile': 'user',
  '/isletme': 'map-marker',
  '/bookings': 'calendar',
  '/reports': 'chart-bar',
  '/admin': 'home',
  '/admin/users': 'users',
  '/admin/pitches': 'map-marker',
  '/admin/audit': 'history',
  '/admin/password': 'lock',
};
function AppMenu({ user, close }: { user: SessionUser; close: () => void }) {
  return (
    <nav aria-label="Ana menü">
      <ul className="layout-menu">
        <li className="layout-root-menuitem">
          <div className="layout-menuitem-root-text">
            {{ Player: 'Oyuncu', Manager: 'Saha yönetimi', Admin: 'Yönetim' }[user.role]}
          </div>
          <ul>
            {roleLinks[user.role].map(([label, path]) => (
              <li key={path}>
                <NavLink
                  end
                  to={path}
                  onClick={close}
                  className={({ isActive }) => (isActive ? 'p-ripple active-route' : 'p-ripple')}
                >
                  <i className={'layout-menuitem-icon pi pi-' + icons[path]} />
                  <span className="layout-menuitem-text">{label}</span>
                  <Ripple />
                </NavLink>
              </li>
            ))}
          </ul>
        </li>
      </ul>
    </nav>
  );
}

function usePreference(key: string, initial: boolean) {
  const [value, set] = useState(() => {
    const stored = localStorage.getItem('sakai.' + key);
    return stored === null ? initial : stored === 'true';
  });
  return [
    value,
    (next: boolean) => {
      localStorage.setItem('sakai.' + key, String(next));
      set(next);
    },
  ] as const;
}

export function SakaiLayout({ user, children }: { user: SessionUser; children: ReactNode }) {
  const { logout } = useAuth();
  const location = useLocation();
  const [overlay, setOverlay] = usePreference('overlay', false);
  const [collapsed, setCollapsed] = usePreference('collapsed', false);
  const [filled, setFilled] = usePreference('filled', false);
  const [ripple, setRipple] = usePreference('ripple', true);
  const { setRipple: configureRipple } = useContext(PrimeReactContext);
  const [scale, setScale] = useState(() =>
    Math.max(13, Math.min(17, Number(localStorage.getItem('sakai.scale')) || 15)),
  );
  const [mobile, setMobile] = useState(() => window.matchMedia('(max-width:991px)').matches);
  const [open, setOpen] = useState(false);
  const [profile, setProfile] = useState(false);
  const [config, setConfig] = useState(false);
  const sidebar = useRef<HTMLElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const topbar = useRef<HTMLElement>(null);
  const floating = mobile || overlay;
  const visible = floating ? open : !collapsed;
  useEffect(() => {
    configureRipple?.(ripple);
  }, [ripple, configureRipple]);
  useEffect(() => {
    const root = document.documentElement;
    const old = root.style.fontSize;
    root.style.fontSize = scale + 'px';
    localStorage.setItem('sakai.scale', String(scale));
    return () => {
      root.style.fontSize = old;
    };
  }, [scale]);
  useEffect(() => {
    const m = window.matchMedia('(max-width:991px)');
    const update = () => {
      setMobile(m.matches);
      setOpen(false);
      setProfile(false);
    };
    m.addEventListener('change', update);
    return () => m.removeEventListener('change', update);
  }, []);
  useEffect(() => {
    setOpen(false);
    setProfile(false);
  }, [location]);
  useEffect(() => {
    if (!open && !profile) return;
    if (open) sidebar.current?.querySelector('a')?.focus();
    if (open && mobile) document.body.classList.add('blocked-scroll');
    const outside = (event: PointerEvent) => {
      if (!(event.target instanceof Node)) return;
      if (!sidebar.current?.contains(event.target) && !trigger.current?.contains(event.target)) setOpen(false);
      if (!topbar.current?.contains(event.target)) setProfile(false);
    };
    const key = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false);
        setProfile(false);
        trigger.current?.focus();
      }
    };
    document.addEventListener('pointerdown', outside);
    document.addEventListener('keydown', key);
    return () => {
      document.body.classList.remove('blocked-scroll');
      document.removeEventListener('pointerdown', outside);
      document.removeEventListener('keydown', key);
    };
  }, [open, mobile, profile]);
  const classes = [
    'layout-wrapper',
    overlay ? 'layout-overlay' : 'layout-static',
    !overlay && collapsed && 'layout-static-inactive',
    mobile && open && 'layout-mobile-active',
    !mobile && overlay && open && 'layout-overlay-active',
    filled && 'p-input-filled',
    !ripple && 'p-ripple-disabled',
  ]
    .filter(Boolean)
    .join(' ');
  const settings = () => {
    setProfile(false);
    setOpen(false);
    setConfig(true);
  };
  return (
    <div className={classes}>
      <header ref={topbar} className="layout-topbar" inert={mobile && open}>
        <Link className="layout-topbar-logo" to="/" aria-label="KadroGol ana sayfa">
          <img src="/logo.png" alt="" />
          KadroGol
        </Link>
        <button
          ref={trigger}
          className="layout-menu-button layout-topbar-button"
          aria-label="Ana menüyü aç veya kapat"
          aria-controls="panel-menu"
          aria-expanded={visible}
          onClick={() => (floating ? setOpen(!open) : setCollapsed(!collapsed))}
        >
          <i className="pi pi-bars" />
        </button>
        <button
          className="layout-topbar-menu-button layout-topbar-button"
          aria-label="Hesap menüsü"
          aria-expanded={profile}
          onClick={() => setProfile(!profile)}
        >
          <i className="pi pi-ellipsis-v" />
        </button>
        <div className={'layout-topbar-menu' + (profile ? ' layout-topbar-menu-mobile-active' : '')}>
          <strong>
            {user.firstName} {user.lastName}
          </strong>
          <button className="layout-topbar-button" aria-label="Panel ayarları" onClick={settings}>
            <i className="pi pi-sliders-h" />
            <span>Panel ayarları</span>
          </button>
          <button className="layout-topbar-button" aria-label="Çıkış yap" onClick={logout}>
            <i className="pi pi-sign-out" />
            <span>Çıkış yap</span>
          </button>
        </div>
      </header>
      <aside id="panel-menu" ref={sidebar} className="layout-sidebar" inert={!visible}>
        {floating && (
          <Button
            text
            label="Menüyü kapat"
            icon="pi pi-times"
            onClick={() => {
              setOpen(false);
              trigger.current?.focus();
            }}
          />
        )}
        <AppMenu user={user} close={() => setOpen(false)} />
      </aside>
      <div className="layout-main-container" inert={mobile && open}>
        <main className="layout-main">{children}</main>
        <footer className="layout-footer">
          <img src="/logo.png" alt="" />
          KadroGol
        </footer>
      </div>
      <button className="layout-config-button config-link" aria-label="Görünümü özelleştir" onClick={settings}>
        <i className="pi pi-cog" />
      </button>
      <Sidebar
        position="right"
        header="Panel ayarları"
        className="layout-config-sidebar"
        visible={config}
        onHide={() => setConfig(false)}
      >
        <div className="config-field">
          <span>Yazı boyutu</span>
          <Button
            rounded
            text
            icon="pi pi-minus"
            aria-label="Küçült"
            disabled={scale <= 13}
            onClick={() => setScale(scale - 1)}
          />
          {scale}
          <Button
            rounded
            text
            icon="pi pi-plus"
            aria-label="Büyüt"
            disabled={scale >= 17}
            onClick={() => setScale(scale + 1)}
          />
        </div>
        <label className="config-field" htmlFor="overlay">
          Yüzer menü
          <InputSwitch inputId="overlay" checked={overlay} onChange={(e) => setOverlay(e.value)} />
        </label>
        <label className="config-field" htmlFor="filled">
          Dolgulu alanlar
          <InputSwitch inputId="filled" checked={filled} onChange={(e) => setFilled(e.value)} />
        </label>
        <label className="config-field" htmlFor="ripple">
          Dalga efekti
          <InputSwitch inputId="ripple" checked={ripple} onChange={(e) => setRipple(e.value)} />
        </label>
      </Sidebar>
      <div className="layout-mask" onClick={() => setOpen(false)} />
    </div>
  );
}
