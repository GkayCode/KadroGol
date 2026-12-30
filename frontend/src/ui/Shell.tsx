import { AdminPassword } from './AdminPassword';
import { DataTable } from 'primereact/datatable';
import { Column } from 'primereact/column';
import { Dialog } from 'primereact/dialog';
import { Toast } from 'primereact/toast';
import { useRef } from 'react';
import { SakaiLayout } from './sakai/SakaiLayout';
import { useEffect, useState } from 'react';
import { PlayerDashboard } from './PlayerDashboard';
import { Link, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { Button } from 'primereact/button';
import { Card } from 'primereact/card';
import { InputText } from 'primereact/inputtext';
import { Dropdown } from 'primereact/dropdown';
import { useAuth } from '../auth/AuthContext';
import { dataService, matchService, type MatchSummary } from '../services/api';
import { AdminWorkspace, ManagerWorkspace, OrganizeMatch, PlayerProfile, PlayerRequests } from './Workspaces';
import { Community } from './Community';

import { roleLinks } from './roleLinks';
export default function Shell() {
  const { user } = useAuth();
  const location = useLocation();
  if (!user) return <Navigate to="/giris" replace />;
  const roleHome = roleLinks[user.role][0][1];
  if (!roleLinks[user.role].some(([, path]) => path === location.pathname)) return <Navigate to={roleHome} replace />;
  return (
    <SakaiLayout user={user}>
      <Routes>
        <Route path="/app" element={<PlayerDashboard />} />
        <Route path="/matches" element={<FindMatches />} />
        <Route path="/community" element={<Community />} />
        <Route path="/organize" element={<OrganizeMatch />} />
        <Route path="/requests" element={<PlayerRequests />} />
        <Route path="/profile" element={<PlayerProfile />} />
        <Route path="/isletme" element={<ManagerWorkspace kind="pitches" />} />
        <Route path="/bookings" element={<ManagerWorkspace kind="bookings" />} />
        <Route path="/reports" element={<ManagerWorkspace kind="reports" />} />
        <Route path="/admin" element={<AdminWorkspace kind="dashboard" />} />
        <Route path="/admin/users" element={<AdminWorkspace kind="users" />} />
        <Route path="/admin/pitches" element={<AdminWorkspace kind="pitches" />} />
        <Route path="/admin/password" element={<AdminPassword />} />
        <Route path="/admin/audit" element={<AdminWorkspace kind="audit" />} />
        <Route
          path="*"
          element={
            <section className="page">
              <h1>Sayfa bulunamadı</h1>
              <Card>Bu sayfayı açma yetkiniz olmayabilir.</Card>
            </section>
          }
        />
      </Routes>
    </SakaiLayout>
  );
}
function FindMatches() {
  const [scope, setScope] = useState<'home' | 'turkey' | 'specific'>('home');
  const [city, setCity] = useState('');
  const [district, setDistrict] = useState('');
  const [date, setDate] = useState('');
  const [position, setPosition] = useState('');
  const [provinces, setProvinces] = useState<Awaited<ReturnType<typeof dataService.provinces>>>([]);
  const [districts, setDistricts] = useState<Awaited<ReturnType<typeof dataService.districts>>>([]);
  const [matches, setMatches] = useState<MatchSummary[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [searched, setSearched] = useState(false);
  const toast = useRef<Toast>(null);
  const [detail, setDetail] = useState<MatchSummary>();
  const [role, setRole] = useState('');
  const [message, setMessage] = useState('');
  const [sending, setSending] = useState(false);
  const open = (m: MatchSummary) => {
    setDetail(m);
    setRole(m.requestedPosition.split(',')[0].trim());
    setMessage('');
  };
  useEffect(() => {
    void search();
  }, []);
  const [hasHomeLocation, setHasHomeLocation] = useState<boolean | null>(null);
  useEffect(() => {
    dataService
      .provinces()
      .then(setProvinces)
      .catch(() => setError('İl listesi yüklenemedi.'));
    dataService
      .me()
      .then((me) => setHasHomeLocation(Boolean(me.profile?.city)))
      .catch(() => setHasHomeLocation(false));
  }, []);
  const search = async (event?: React.FormEvent) => {
    event?.preventDefault();
    setLoading(true);
    setError('');
    setSearched(true);
    try {
      setMatches(
        await matchService.search({
          city: scope === 'specific' ? city || undefined : undefined,
          district: scope === 'specific' ? district || undefined : undefined,
          allTurkey: scope === 'turkey',
          date: date || undefined,
          position: position || undefined,
        }),
      );
    } catch {
      setError('Maçlar yüklenemedi. API bağlantısını kontrol edip yeniden deneyin.');
    } finally {
      setLoading(false);
    }
  };
  const chooseCity = async (value: string) => {
    setCity(value);
    setDistrict('');
    const province = provinces.find((item) => item.name === value);
    if (!province) {
      setDistricts([]);
      return;
    }
    try {
      setDistricts(await dataService.districts(province.id));
    } catch {
      setError('İlçe listesi yüklenemedi.');
    }
  };
  const join = async (match: MatchSummary) => {
    setSending(true);
    try {
      await dataService.join(match.id, role.trim(), message.trim());
      setDetail(undefined);
      toast.current?.show({
        severity: 'success',
        summary: 'Katılım isteğin gönderildi.',
        detail: 'Durumunu İsteklerim sayfasından izleyebilirsin.',
      });
    } catch {
      toast.current?.show({
        severity: 'error',
        summary: 'İstek gönderilemedi.',
        detail: 'Daha önce başvurmuş veya maç dolmuş olabilir.',
      });
    } finally {
      setSending(false);
    }
  };
  return (
    <section className="page">
      <div className="eyebrow">SAHAYA ÇIK</div>
      <h1>Maç bul</h1>
      <p className="lead">İlindeki açık maçları keşfet veya aramanı Türkiye geneline aç.</p>
      {hasHomeLocation === false && (
        <div className="location-notice" role="status">
          <i className="pi pi-map-marker" />
          <span>
            <b>İlini seçerek yakınındaki maçları bul.</b>
            <small>Konumunu profilinden ekleyebilir veya tüm Türkiye’de arayabilirsin.</small>
          </span>
          <Link to="/profile">
            Profilimde il seç <i className="pi pi-arrow-right" />
          </Link>
        </div>
      )}
      <Card>
        <form className="filters location-match-filters" onSubmit={search}>
          <label>
            Arama alanı
            <Dropdown
              value={scope}
              onChange={(event) => {
                setScope(event.value);
                setCity('');
                setDistrict('');
                setDistricts([]);
              }}
              options={[
                { label: 'İlim', value: 'home' },
                { label: 'Tüm Türkiye', value: 'turkey' },
                { label: 'Belirli il / ilçe', value: 'specific' },
              ]}
            />
          </label>
          {scope === 'specific' && (
            <>
              <label>
                İl
                <Dropdown
                  value={city}
                  onChange={(event) => void chooseCity(event.value)}
                  options={provinces.map((item) => ({ label: item.name, value: item.name }))}
                  placeholder="İl seç"
                />
              </label>
              <label>
                İlçe
                <Dropdown
                  value={district}
                  onChange={(event) => setDistrict(event.value)}
                  options={districts.map((item) => ({ label: item.name, value: item.name }))}
                  placeholder={city ? 'Tüm ilçeler' : 'Önce il seç'}
                  disabled={!city}
                  showClear
                />
              </label>
            </>
          )}
          <label>
            Tarih
            <InputText type="date" value={date} onChange={(event) => setDate(event.target.value)} />
          </label>
          <label>
            Mevki
            <InputText value={position} onChange={(event) => setPosition(event.target.value)} placeholder="Orta saha" />
          </label>
          <Button type="submit" label="Maç ara" icon="pi pi-search" loading={loading} />
        </form>
      </Card>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <Toast ref={toast} />
      <div className="match-list">
        {matches.length > 0 && (
          <DataTable
            value={matches}
            dataKey="id"
            paginator
            rows={10}
            paginatorTemplate="PrevPageLink PageLinks NextPageLink"
            loading={loading}
            onRowClick={(e) => open(e.data as MatchSummary)}
            rowHover
          >
            <Column
              header="Saha"
              body={(m: MatchSummary) => (
                <Button text label={m.pitch || m.city + ' / ' + m.district} onClick={() => open(m)} />
              )}
            />
            <Column
              header="Tarih"
              field="matchDateTime"
              sortable
              body={(m: MatchSummary) => new Date(m.matchDateTime).toLocaleString('tr-TR')}
            />
            <Column header="Mevki" field="requestedPosition" />
            <Column header="Eksik" body={(m: MatchSummary) => m.maxPlayers - m.currentPlayers} />
            <Column
              header="Kişi başı"
              field="perPlayerFee"
              sortable
              body={(m: MatchSummary) => m.perPlayerFee.toFixed(2) + ' ₺'}
            />
          </DataTable>
        )}
        <Dialog
          visible={!!detail}
          header={detail?.pitch || 'Eksik oyuncu ilanı'}
          onHide={() => setDetail(undefined)}
          style={{ width: 'min(92vw, 30rem)' }}
        >
          {detail && (
            <div className="auth-form">
              <p>
                {detail.city} / {detail.district} · {new Date(detail.matchDateTime).toLocaleString('tr-TR')} ·{' '}
                {detail.durationMinutes} dk
              </p>
              <b>
                {detail.maxPlayers - detail.currentPlayers} kişi eksik · {detail.requestedPosition}
              </b>
              <strong style={{ fontSize: '1.6rem' }}>Katılım Ücreti {detail.perPlayerFee.toFixed(2)} ₺</strong>
              <label>
                Başvurduğun mevki
                <InputText maxLength={160} value={role} onChange={(e) => setRole(e.target.value)} />
              </label>
              <label>
                Mesaj
                <InputText maxLength={500} value={message} onChange={(e) => setMessage(e.target.value)} />
              </label>
              <Button
                label="Katılma İsteği Gönder"
                loading={sending}
                disabled={!role.trim()}
                onClick={() => join(detail)}
              />
            </div>
          )}
        </Dialog>
        {searched && !loading && !error && matches.length === 0 && (
          <Card className="empty-state">
            <span className="empty-icon">
              <i className="pi pi-search" />
            </span>
            <b>Bu aramada açık maç bulunamadı</b>
            <p>Konumu genişlet veya filtreleri değiştir.</p>
            <Button
              label="Tüm Türkiye'de ara"
              outlined
              onClick={() => {
                setScope('turkey');
                setCity('');
                setDistrict('');
                setSearched(true);
                void matchService
                  .search({ allTurkey: true })
                  .then(setMatches)
                  .catch(() => setError('Maçlar yüklenemedi.'));
              }}
            />
          </Card>
        )}
      </div>
    </section>
  );
}
