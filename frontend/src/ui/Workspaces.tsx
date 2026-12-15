import { useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { Button } from 'primereact/button';
import { Card } from 'primereact/card';
import { Dialog } from 'primereact/dialog';
import { InputText } from 'primereact/inputtext';
import { Dropdown } from 'primereact/dropdown';
import { Tag } from 'primereact/tag';
import { dataService, type DistrictOption, type PitchSummary, type ProvinceOption } from '../services/api';

function Page({ title, subtitle, children }: { title: string; subtitle?: string; children: ReactNode }) { return <section className="page"><div className="eyebrow">KADROTAMAM</div><h1>{title}</h1>{subtitle && <p className="lead">{subtitle}</p>}{children}</section>; }
function ErrorText({ error }: { error: string }) { return error ? <p className="error" role="alert">{error}</p> : null; }
function localDateInput(date: Date) { return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`; }

export function OrganizeMatch() {
  const [pitches, setPitches] = useState<PitchSummary[]>([]); const [pitchId, setPitchId] = useState<number | null>(null); const [date, setDate] = useState(''); const [duration, setDuration] = useState(60); const [price, setPrice] = useState(0); const [players, setPlayers] = useState(14); const [position, setPosition] = useState(''); const [busy, setBusy] = useState(false); const [error, setError] = useState(''); const [success, setSuccess] = useState('');
  useEffect(() => { dataService.pitches().then(setPitches).catch(() => setError('Aktif sahalar yüklenemedi.')); }, []);
  const submit = async (e: FormEvent) => { e.preventDefault(); if (!pitchId || !date || !position.trim() || players < 2 || duration < 30 || price < 0) { setError('Saha, tarih, mevki, süre, kapasite ve ücret alanlarını kontrol edin.'); return; } setBusy(true); setError(''); try { await dataService.createMatch({ pitchId, matchDateTime: new Date(date).toISOString(), durationMinutes: duration, totalPrice: price, maxPlayers: players, requestedPosition: position.trim() }); setSuccess('Maç oluşturuldu. Gelen istekleri İsteklerim ekranından yönetebilirsiniz.'); } catch { setError('Maç oluşturulamadı. Saha saatinde başka bir maç bulunmadığını kontrol edin.'); } finally { setBusy(false); } };
  return <Page title="Maç düzenle" subtitle="Aktif bir saha seç, maç bilgilerini belirle ve eksik mevkiyi belirt."><Card><form className="auth-form" onSubmit={submit}><label>Aktif saha<Dropdown required value={pitchId} onChange={e => setPitchId(e.value)} options={pitches.map(p => ({ label: `${p.name} · ${p.city}/${p.district}`, value: p.id }))} placeholder="Saha seç" /></label><label>Tarih ve saat<InputText required type="datetime-local" value={date} onChange={e => setDate(e.target.value)} /></label><div className="form-grid"><label>Süre (dakika)<InputText required type="number" min={30} max={180} value={String(duration)} onChange={e => setDuration(Number(e.target.value))} /></label><label>Toplam ücret (₺)<InputText required type="number" min={0} step="0.01" value={String(price)} onChange={e => setPrice(Number(e.target.value))} /></label><label>Oyuncu kapasitesi<InputText required type="number" min={2} max={30} value={String(players)} onChange={e => setPlayers(Number(e.target.value))} /></label><label>Aranan mevki<InputText required value={position} onChange={e => setPosition(e.target.value)} placeholder="Orta saha" /></label></div><ErrorText error={error} />{success && <p className="success">{success}</p>}<Button type="submit" label="Maçı oluştur" loading={busy} /></form></Card>{pitches.length === 0 && <Card className="empty-state"><p>Maç düzenlemek için önce bir yönetici tarafından onaylanmış saha ilanı bulunmalı.</p></Card>}</Page>;
}

export function PlayerRequests() {
  const [sent, setSent] = useState<Awaited<ReturnType<typeof dataService.requests>>>([]);
  const [matches, setMatches] = useState<Awaited<ReturnType<typeof dataService.ownMatches>>>([]);
  const [selected, setSelected] = useState<number | null>(null);
  const [incoming, setIncoming] = useState<Awaited<ReturnType<typeof dataService.incoming>>>([]);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);
  const selectedMatch = matches.find(match => match.id === selected);
  const canClose = selectedMatch?.status === 'Open' || selectedMatch?.status === 'Full';
  const canComplete = canClose && new Date(selectedMatch.matchDateTime).getTime() + selectedMatch.durationMinutes * 60_000 <= Date.now();

  const refresh = async () => {
    try {
      const [ownRequests, ownMatches] = await Promise.all([dataService.requests(), dataService.ownMatches()]);
      const matchId = selected && ownMatches.some(match => match.id === selected) ? selected : ownMatches[0]?.id ?? null;
      setSent(ownRequests);
      setMatches(ownMatches);
      setSelected(matchId);
      setIncoming(matchId ? await dataService.incoming(matchId) : []);
      setError('');
    } catch {
      setError('İstekler yüklenemedi.');
    }
  };

  useEffect(() => { void refresh(); }, []);

  const decide = async (matchId: number, requestId: number, approve: boolean) => {
    setBusy(true);
    try {
      await dataService.decide(matchId, requestId, approve);
      await refresh();
      setNotice(approve ? 'Oyuncu maça eklendi.' : 'İstek reddedildi.');
    } catch {
      setError('İstek güncellenemedi. Maç kapasitesi dolmuş olabilir.');
    } finally {
      setBusy(false);
    }
  };

  const closeMatch = async (status: 'Completed' | 'Cancelled') => {
    if (!selectedMatch) return;
    setBusy(true);
    try {
      await dataService.updateMatchStatus(selectedMatch.id, status);
      await refresh();
      setNotice(status === 'Completed' ? 'Maç tamamlandı. Oyuncuların geçmişine eklendi.' : 'Maç iptal edildi.');
    } catch {
      setError('Maç durumu değiştirilemedi. Maç süresini ve güncel durumunu kontrol edin.');
    } finally {
      setBusy(false);
    }
  };

  return <Page title="İsteklerim" subtitle="Başvurularını izle ve düzenlediğin maçları yönet.">
    <ErrorText error={error} />
    {notice && <p className="success" role="status">{notice}</p>}
    <div className="section-grid">
      <Card><h2>Gönderdiğim istekler</h2>
        {sent.length ? sent.map(request => <div className="data-row" key={request.id}>
          <div><b>{request.pitch}</b><small>{new Date(request.matchDateTime).toLocaleString('tr-TR')} · {request.requestedPosition}</small></div>
          <Tag value={request.status} severity={request.status === 'Approved' ? 'success' : request.status === 'Rejected' ? 'danger' : 'warning'} />
        </div>) : <p className="muted">Henüz katılma isteği göndermedin.</p>}
      </Card>
      <Card><h2>Düzenlediğim maçlar</h2>
        <Dropdown className="full-width" value={selected} onChange={async event => {
          setSelected(event.value);
          try { setIncoming(await dataService.incoming(event.value)); setError(''); }
          catch { setError('Bu maçın istekleri alınamadı.'); }
        }} options={matches.map(match => ({ label: `${match.pitch} · ${new Date(match.matchDateTime).toLocaleDateString('tr-TR')}`, value: match.id }))} placeholder="Maç seç" />
        {selectedMatch && <div className="match-actions">
          <Tag value={selectedMatch.status} severity={selectedMatch.status === 'Completed' ? 'success' : selectedMatch.status === 'Cancelled' ? 'danger' : 'info'} />
          <span>{selectedMatch.currentPlayers}/{selectedMatch.maxPlayers} oyuncu</span>
          {canClose && <div className="row-actions">
            <Button size="small" label="Maçı tamamla" icon="pi pi-check" disabled={!canComplete || busy} onClick={() => closeMatch('Completed')} />
            <Button size="small" label="Maçı iptal et" severity="danger" outlined disabled={busy} onClick={() => closeMatch('Cancelled')} />
          </div>}
        </div>}
        {incoming.filter(request => request.status === 'Pending').map(request => <div className="data-row" key={request.id}>
          <div><b>{request.user}</b><small>{request.requestedPosition}{request.message ? ` · ${request.message}` : ''}</small></div>
          <div className="row-actions">
            <Button size="small" icon="pi pi-check" aria-label="İsteği onayla" disabled={busy || !canClose} onClick={() => selected && decide(selected, request.id, true)} />
            <Button size="small" severity="danger" outlined icon="pi pi-times" aria-label="İsteği reddet" disabled={busy || !canClose} onClick={() => selected && decide(selected, request.id, false)} />
          </div>
        </div>)}
        {selected && incoming.filter(request => request.status === 'Pending').length === 0 && <p className="muted">Bekleyen istek yok.</p>}
      </Card>
    </div>
  </Page>;
}

export function PlayerProfile() {
  const [profile, setProfile] = useState({ avatarUrl: '', bio: '', goalkeeperStar: 1, defenderStar: 1, midfielderStar: 1, forwardStar: 1, allowEmailSharing: false, showInCommunity: true, city: '', district: '' }); const [history, setHistory] = useState<Awaited<ReturnType<typeof dataService.history>> | null>(null); const [provinces, setProvinces] = useState<ProvinceOption[]>([]); const [districts, setDistricts] = useState<DistrictOption[]>([]); const [error, setError] = useState(''); const [saved, setSaved] = useState(false);
  useEffect(() => { Promise.all([dataService.me(), dataService.history(), dataService.provinces()]).then(async ([me, h, allProvinces]) => { const currentCity = me.profile?.city ?? ''; const currentProvince = allProvinces.find(item => item.name === currentCity); setProvinces(allProvinces); if (currentProvince) setDistricts(await dataService.districts(currentProvince.id)); setProfile({ avatarUrl: me.profile?.avatarUrl ?? '', bio: me.profile?.bio ?? '', goalkeeperStar: me.profile?.goalkeeperStar ?? 1, defenderStar: me.profile?.defenderStar ?? 1, midfielderStar: me.profile?.midfielderStar ?? 1, forwardStar: me.profile?.forwardStar ?? 1, allowEmailSharing: me.profile?.allowEmailSharing ?? false, showInCommunity: me.profile?.showInCommunity ?? true, city: currentCity, district: me.profile?.district ?? '' }); setHistory(h); }).catch(() => setError('Profil bilgileri yüklenemedi.')); }, []);
  const submit = async (e: FormEvent) => { e.preventDefault(); if (Boolean(profile.city) !== Boolean(profile.district)) { setError('Konum için il ve ilçe birlikte seçilmeli.'); return; } try { await dataService.profile({ ...profile, avatarUrl: profile.avatarUrl || null, city: profile.city || null, district: profile.district || null }); setSaved(true); setError(''); } catch { setError('Profil kaydedilemedi. İl/ilçe seçimini ve yıldızları kontrol edin.'); } };
  const chooseCity = async (city: string) => { const province = provinces.find(item => item.name === city); setProfile(current => ({ ...current, city, district: '' })); if (!province) { setDistricts([]); return; } try { setDistricts(await dataService.districts(province.id)); } catch { setError('İlçe listesi yüklenemedi.'); } };
  const starField = (label: string, field: 'goalkeeperStar' | 'defenderStar' | 'midfielderStar' | 'forwardStar') => <label>{label}<InputText type="number" min={1} max={5} value={String(profile[field])} onChange={e => setProfile({ ...profile, [field]: Number(e.target.value) })} /></label>;
  return <Page title="Profil ve sosyal ağ" subtitle="Oyuncu profilini güncelle, yaşadığın ili belirle ve birlikte oynadığın kişileri gör."><div className="section-grid"><Card><h2>Oyuncu profilim</h2><form className="auth-form" onSubmit={submit}><div className="form-grid"><label>Yaşadığın il (isteğe bağlı)<Dropdown value={profile.city} options={provinces.map(item => ({ label: item.name, value: item.name }))} onChange={event => void chooseCity(event.value ?? '')} placeholder="İl seç" showClear /></label><label>İlçe (isteğe bağlı)<Dropdown value={profile.district} options={districts.map(item => ({ label: item.name, value: item.name }))} onChange={event => setProfile({ ...profile, district: event.value })} placeholder={profile.city ? 'İlçe seç' : 'Önce il seç'} disabled={!profile.city} showClear /></label></div><label>Kısa biyografi<InputText value={profile.bio} onChange={e => setProfile({ ...profile, bio: e.target.value })} maxLength={1000} /></label><label>Avatar adresi<InputText type="url" value={profile.avatarUrl} onChange={e => setProfile({ ...profile, avatarUrl: e.target.value })} /></label><div className="form-grid">{starField('Kaleci', 'goalkeeperStar')}{starField('Defans', 'defenderStar')}{starField('Orta saha', 'midfielderStar')}{starField('Forvet', 'forwardStar')}</div><label className="check-label"><input type="checkbox" checked={profile.allowEmailSharing} onChange={e => setProfile({ ...profile, allowEmailSharing: e.target.checked })} /> Onaylı maç oyuncuları e-posta adresimi isteyebilsin</label><label className="check-label"><input type="checkbox" checked={profile.showInCommunity} onChange={e => setProfile({ ...profile, showInCommunity: e.target.checked })} /> Yeni oyuncular bölümünde görün (kaydından sonraki ilk 30 gün)</label><ErrorText error={error} />{saved && <p className="success">Profil kaydedildi.</p>}<Button type="submit" label="Profili kaydet" /></form></Card><Card><h2>Birlikte oynadıklarım</h2>{history?.teammates.length ? history.teammates.map(x => <div className="data-row" key={x.userId}><b>{x.name}</b><small>{x.matchesTogether} tamamlanmış maç</small></div>) : <p className="muted">Tamamlanmış maçlardan sonra takım arkadaşların burada görünür.</p>}<h2 className="subheading">Maç geçmişi</h2>{history?.matches.map(x => <div className="data-row" key={x.matchId}><b>{x.pitch}</b><small>{new Date(x.matchDateTime).toLocaleDateString('tr-TR')}</small></div>)}</Card></div></Page>;
}

export function ManagerWorkspace({ kind }: { kind: 'pitches' | 'bookings' | 'reports' }) {
  const [pitches, setPitches] = useState<PitchSummary[]>([]); const [provinces, setProvinces] = useState<ProvinceOption[]>([]); const [districts, setDistricts] = useState<DistrictOption[]>([]); const [city, setCity] = useState(''); const [district, setDistrict] = useState(''); const [pitchName, setPitchName] = useState(''); const [address, setAddress] = useState(''); const [pricePerHour, setPricePerHour] = useState(''); const [hasParking, setHasParking] = useState(false); const [hasShower, setHasShower] = useState(false); const [editingId, setEditingId] = useState<number | null>(null); const [error, setError] = useState(''); const [notice, setNotice] = useState(''); const [busy, setBusy] = useState(false); const [selected, setSelected] = useState<number | null>(null); const [bookings, setBookings] = useState<Awaited<ReturnType<typeof dataService.managerMatches>>>([]); const [selectedBooking, setSelectedBooking] = useState<Awaited<ReturnType<typeof dataService.managerMatches>>[number] | null>(null); const [calendarDate, setCalendarDate] = useState(() => localDateInput(new Date())); const [calendarView, setCalendarView] = useState<'day' | 'week'>('week'); const [report, setReport] = useState<{ matchCount: number; expectedRevenue: number } | null>(null); const [from, setFrom] = useState(''); const [to, setTo] = useState('');
  useEffect(() => { dataService.managerPitches().then(p => { setPitches(p); if (p[0]) setSelected(p[0].id); }).catch(() => setError('Saha bilgileri yüklenemedi.')); dataService.provinces().then(setProvinces).catch(() => setError('İl listesi yüklenemedi.')); }, []);
  useEffect(() => { if (kind !== 'bookings' || !selected) { setBookings([]); return; } setError(''); dataService.managerMatches(selected).then(setBookings).catch(() => setError('Rezervasyonlar yüklenemedi.')); }, [kind, selected]);
  const chooseCity = async (value: string) => { const province = provinces.find(item => item.name === value); setCity(value); setDistrict(''); if (!province) { setDistricts([]); return; } try { setDistricts(await dataService.districts(province.id)); } catch { setError('İlçe listesi yüklenemedi.'); } };
  const resetPitchForm = () => { setEditingId(null); setPitchName(''); setCity(''); setDistrict(''); setDistricts([]); setAddress(''); setPricePerHour(''); setHasParking(false); setHasShower(false); };
  const editPitch = async (pitch: PitchSummary) => { setEditingId(pitch.id); setPitchName(pitch.name); setAddress(pitch.address); setPricePerHour(String(pitch.pricePerHour)); setHasParking(pitch.hasParking); setHasShower(pitch.hasShower); await chooseCity(pitch.city); setDistrict(pitch.district); setNotice(''); };
  const savePitch = async (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); if (!district || !city) { setError('İl ve ilçe seçin.'); return; } setBusy(true); setError(''); setNotice(''); const input = { name: pitchName.trim(), city, district, address: address.trim(), pricePerHour: Number(pricePerHour), hasParking, hasShower }; try { if (editingId) { await dataService.updatePitch(editingId, input); setNotice('Saha bilgileri güncellendi.'); } else { await dataService.createPitch(input); setNotice('Saha kaydedildi; admin onayından sonra maçlarda seçilebilir.'); } setPitches(await dataService.managerPitches()); resetPitchForm(); } catch { setError('Saha kaydedilemedi. Bilgileri kontrol edip tekrar deneyin.'); } finally { setBusy(false); } };
  const moveDate = (amount: number) => { const next = new Date(`${calendarDate}T12:00:00`); next.setDate(next.getDate() + amount); setCalendarDate(localDateInput(next)); };
  const monday = new Date(`${calendarDate}T12:00:00`); monday.setDate(monday.getDate() - ((monday.getDay() + 6) % 7));
  const visibleDays = calendarView === 'day' ? [new Date(`${calendarDate}T12:00:00`)] : Array.from({ length: 7 }, (_, index) => { const date = new Date(monday); date.setDate(monday.getDate() + index); return date; });
  const dateKey = (date: Date) => localDateInput(date);
  const matchesOn = (date: Date) => bookings.filter(booking => dateKey(new Date(booking.matchDateTime)) === dateKey(date));
  if (kind === 'pitches') return <Page title="Saha yönetimi" subtitle="Sahalarını ekle, bilgilerini güncelle. Yeni saha başvuruları admin onayına gönderilir."><ErrorText error={error} />{notice && <p className="success" role="status">{notice}</p>}<div className="section-grid"><Card><h2>{editingId ? 'Sahayı düzenle' : 'Yeni saha ekle'}</h2><form className="auth-form" onSubmit={savePitch}><label>Saha adı<InputText required maxLength={140} value={pitchName} onChange={e => setPitchName(e.target.value)} /></label><div className="form-grid"><label>İl<Dropdown value={city} options={provinces.map(item => ({ label: item.name, value: item.name }))} onChange={event => void chooseCity(event.value)} placeholder="İl seç" required /></label><label>İlçe<Dropdown value={district} options={districts.map(item => ({ label: item.name, value: item.name }))} onChange={event => setDistrict(event.value)} placeholder={city ? 'İlçe seç' : 'Önce il seç'} disabled={!city} required /></label></div><label>Adres<InputText required maxLength={500} value={address} onChange={e => setAddress(e.target.value)} /></label><label>Saatlik ücret (₺)<InputText required type="number" min="1" step="0.01" value={pricePerHour} onChange={e => setPricePerHour(e.target.value)} /></label><label className="check-label"><input type="checkbox" checked={hasParking} onChange={e => setHasParking(e.target.checked)} /> Otopark var</label><label className="check-label"><input type="checkbox" checked={hasShower} onChange={e => setHasShower(e.target.checked)} /> Duş var</label><div className="row-actions"><Button type="submit" label={editingId ? 'Değişiklikleri kaydet' : 'Saha başvurusu gönder'} loading={busy} /><Button type="button" text label="Formu temizle" onClick={resetPitchForm} /></div></form></Card><Card><h2>Sahalarım</h2>{pitches.map(p => <div className="data-row" key={p.id}><div><b>{p.name}</b><small>{p.city}/{p.district} · ₺{p.pricePerHour}/saat · {p.address}</small><Tag value={p.isActive ? 'Aktif' : 'Onay bekliyor'} severity={p.isActive ? 'success' : 'warning'} /></div><Button size="small" outlined icon="pi pi-pencil" label="Düzenle" aria-label={`${p.name} sahasını düzenle`} onClick={() => void editPitch(p)} /></div>)}{pitches.length === 0 && <div className="empty-state"><p className="muted">Henüz saha kaydı yok. Yeni saha başvurusu göndererek başlayabilirsin.</p></div>}</Card></div></Page>;
  if (kind === 'bookings') return <Page title="Rezervasyon takvimi" subtitle="Sahalarındaki maçları ve uygun saatleri gün veya hafta görünümünde takip et."><Card><div className="calendar-toolbar"><Dropdown value={selected} onChange={e => setSelected(e.value)} options={pitches.map(p => ({ label: p.name, value: p.id }))} placeholder="Saha seç" aria-label="Rezervasyon sahası" /><div className="calendar-controls"><Button text icon="pi pi-angle-left" aria-label="Önceki dönem" onClick={() => moveDate(calendarView === 'day' ? -1 : -7)} /><Button text label="Bugün" onClick={() => setCalendarDate(localDateInput(new Date()))} /><Button text icon="pi pi-angle-right" aria-label="Sonraki dönem" onClick={() => moveDate(calendarView === 'day' ? 1 : 7)} /><InputText type="date" value={calendarDate} aria-label="Takvim tarihi" onChange={e => e.target.value && setCalendarDate(e.target.value)} /><Dropdown value={calendarView} onChange={e => setCalendarView(e.value)} options={[{ label: 'Hafta', value: 'week' }, { label: 'Gün', value: 'day' }]} aria-label="Takvim görünümü" /></div></div><ErrorText error={error} />{pitches.length === 0 ? <div className="empty-state"><b>Takvim için saha ekle</b><p className="muted">Sahaların onaylandığında rezervasyonlar burada görünür.</p></div> : selected && <div className={`booking-calendar ${calendarView}`} aria-live="polite">{visibleDays.map(day => { const dayMatches = matchesOn(day); const freeHours = Array.from({ length: 15 }, (_, index) => index + 8).filter(hour => { const slotStart = new Date(day); slotStart.setHours(hour, 0, 0, 0); const slotEnd = new Date(slotStart.getTime() + 60 * 60_000); if (slotStart <= new Date()) return false; return !dayMatches.some(booking => { const bookingStart = new Date(booking.matchDateTime); const bookingEnd = new Date(bookingStart.getTime() + booking.durationMinutes * 60_000); return bookingStart < slotEnd && bookingEnd > slotStart; }); }); return <section className="booking-day" key={dateKey(day)}><header><b>{day.toLocaleDateString('tr-TR', { weekday: 'long' })}</b><time>{day.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long' })}</time></header>{dayMatches.length ? dayMatches.map(b => <article className={`booking-event ${b.status.toLowerCase()}`} key={b.id} role="button" tabIndex={0} aria-label={`${b.pitch}, ${b.creator}, maç ayrıntılarını aç`} onClick={() => setSelectedBooking(b)} onKeyDown={event => { if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); setSelectedBooking(b); } }}><div><time>{new Date(b.matchDateTime).toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' })}</time><b>{b.creator}</b><small>{b.durationMinutes} dk · ₺{b.totalPrice.toFixed(2)} · {b.currentPlayers}/{b.maxPlayers} oyuncu</small></div><Tag value={b.status === 'Full' ? 'Dolu' : b.status === 'Open' ? 'Açık kadro' : b.status === 'Completed' ? 'Tamamlandı' : b.status} severity={b.status === 'Full' ? 'success' : b.status === 'Cancelled' ? 'danger' : 'info'} /></article>) : <p className="calendar-empty">Bu gün planlı maç yok.</p>}<div className="booking-availability"><small>Uygun 1 saatlik başlangıçlar · 08.00–23.00</small>{freeHours.length ? <div>{freeHours.map(hour => <span key={hour}>{String(hour).padStart(2, '0')}:00</span>)}</div> : <p>Uygun saat görünmüyor.</p>}</div></section>; })}</div>}</Card>{selectedBooking && <Dialog header="Maç ayrıntıları" visible modal onHide={() => setSelectedBooking(null)} style={{ width: 'min(92vw, 480px)' }}><div className="booking-detail-grid"><div><small>Saha</small><b>{selectedBooking.pitch}</b></div><div><small>Maç kurucusu</small><b>{selectedBooking.creator}</b></div><div><small>Tarih ve saat</small><b>{new Date(selectedBooking.matchDateTime).toLocaleString('tr-TR')}</b></div><div><small>Durum</small><b>{selectedBooking.status === 'Full' ? 'Dolu' : selectedBooking.status === 'Open' ? 'Açık kadro' : selectedBooking.status}</b></div><div><small>Kadro</small><b>{selectedBooking.currentPlayers}/{selectedBooking.maxPlayers} oyuncu · {Math.max(0, selectedBooking.maxPlayers - selectedBooking.currentPlayers)} eksik</b></div><div><small>Süre ve toplam ücret</small><b>{selectedBooking.durationMinutes} dk · ₺{selectedBooking.totalPrice.toFixed(2)}</b></div></div></Dialog>}</Page>;
  const loadReport = async (e: FormEvent) => { e.preventDefault(); try { setReport(await dataService.report(from, to)); setError(''); } catch { setError('Rapor alınamadı; tarih aralığını kontrol edin.'); } };
  return <Page title="Finansal raporlar" subtitle="Tarih aralığındaki maç sayısını ve beklenen geliri incele."><Card><form className="filters report-filters" onSubmit={loadReport}><label>Başlangıç<InputText required type="date" value={from} onChange={e => setFrom(e.target.value)} /></label><label>Bitiş<InputText required type="date" value={to} onChange={e => setTo(e.target.value)} /></label><Button type="submit" label="Raporu getir" /></form><ErrorText error={error} />{report && <div className="stats"><Card><small>Maç sayısı</small><h2>{report.matchCount}</h2></Card><Card><small>Beklenen gelir</small><h2>₺{report.expectedRevenue.toFixed(2)}</h2></Card></div>}</Card></Page>;
}

export function AdminWorkspace({ kind }: { kind: 'dashboard' | 'users' | 'pitches' | 'audit' }) {
  const [stats, setStats] = useState<Record<string, number>>({}); const [users, setUsers] = useState<Awaited<ReturnType<typeof dataService.users>>>([]); const [search, setSearch] = useState(''); const [pitches, setPitches] = useState<Awaited<ReturnType<typeof dataService.pendingPitches>>>([]); const [audit, setAudit] = useState<Awaited<ReturnType<typeof dataService.audit>>>([]); const [error, setError] = useState('');
  useEffect(() => { if (kind === 'dashboard') dataService.adminStats().then(setStats).catch(() => setError('İstatistikler yüklenemedi.')); if (kind === 'users') dataService.users('').then(setUsers).catch(() => setError('Kullanıcılar yüklenemedi.')); if (kind === 'pitches') dataService.pendingPitches().then(setPitches).catch(() => setError('Saha listesi yüklenemedi.')); if (kind === 'audit') dataService.audit().then(setAudit).catch(() => setError('Audit kayıtları yüklenemedi.')); }, [kind]);
  const reloadUsers = async (term: string) => { try { setUsers(await dataService.users(term)); } catch { setError('Kullanıcılar yüklenemedi.'); } };
  if (kind === 'dashboard') return <Page title="Yönetim özeti" subtitle="KadroTamam sistemindeki temel ölçümleri takip et."><ErrorText error={error} /><div className="stats">{Object.entries(stats).map(([k, v]) => <Card key={k}><small>{({ users: 'Kullanıcı', activeUsers: 'Aktif hesap', pitches: 'Saha', pendingPitches: 'Onay bekleyen saha', matches: 'Maç' } as Record<string, string>)[k] ?? k}</small><h2>{v}</h2></Card>)}</div></Page>;
  if (kind === 'users') return <Page title="Kullanıcılar" subtitle="Hesap ara, etkinlik durumunu yönet."><Card><form className="filters report-filters" onSubmit={e => { e.preventDefault(); void reloadUsers(search); }}><label>Ad veya e-posta<InputText value={search} onChange={e => setSearch(e.target.value)} /></label><Button type="submit" label="Ara" /></form><ErrorText error={error} />{users.map(u => <div className="data-row" key={u.id}><div><b>{u.firstName} {u.lastName}</b><small>{u.email} · {u.role}</small></div><Button size="small" severity={u.isActive ? 'danger' : 'success'} outlined label={u.isActive ? 'Devre dışı bırak' : 'Etkinleştir'} onClick={async () => { try { await dataService.setUserActive(u.id, !u.isActive); await reloadUsers(search); } catch { setError('Hesap durumu değiştirilemedi.'); } }} /></div>)}</Card></Page>;
  if (kind === 'pitches') return <Page title="Saha onayları" subtitle="Yeni saha başvurularını incele ve ilanları onayla."><Card><ErrorText error={error} />{pitches.map(p => <div className="data-row" key={p.id}><div><b>{p.name}</b><small>{p.city}/{p.district} · {p.manager} · ₺{p.pricePerHour}/saat</small></div><Button size="small" label="Onayla" icon="pi pi-check" onClick={async () => { try { await dataService.approvePitch(p.id); setPitches(await dataService.pendingPitches()); } catch { setError('Saha onaylanamadı.'); } }} /></div>)}{pitches.length === 0 && <p className="muted">Onay bekleyen saha yok.</p>}</Card></Page>;
  return <Page title="Audit kayıtları" subtitle="Yönetim işlemlerinin izini görüntüle."><Card><ErrorText error={error} />{audit.map(a => <div className="data-row" key={a.id}><div><b>{a.action} · {a.entityType} #{a.entityId}</b><small>{a.actorId ? `Yönetici #${a.actorId}` : 'Sistem'} · {new Date(a.createdAt).toLocaleString('tr-TR')}</small></div></div>)}</Card></Page>;
}
