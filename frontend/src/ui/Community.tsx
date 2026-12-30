import { useEffect, useState, type FormEvent } from 'react';
import { Button } from 'primereact/button';
import { Card } from 'primereact/card';
import { Dropdown } from 'primereact/dropdown';
import { InputText } from 'primereact/inputtext';
import { Tag } from 'primereact/tag';
import { Link } from 'react-router-dom';
import { dataService, type DistrictOption, type NewPlayer, type PitchSummary, type ProvinceOption, type SocialPost } from '../services/api';

type Scope = 'home' | 'turkey' | 'specific';
type Filters = { scope: Scope; city: string; district: string; from: string; to: string; position: string };

export function Community() {
  const [posts, setPosts] = useState<SocialPost[]>([]);
  const [newPlayers, setNewPlayers] = useState<NewPlayer[]>([]);
  const [pitches, setPitches] = useState<PitchSummary[]>([]);
  const [matches, setMatches] = useState<Awaited<ReturnType<typeof dataService.ownMatches>>>([]);
  const [players, setPlayers] = useState<Awaited<ReturnType<typeof dataService.socialPlayers>>>([]);
  const [invites, setInvites] = useState<Awaited<ReturnType<typeof dataService.socialInvitations>>>([]);
  const [provinces, setProvinces] = useState<ProvinceOption[]>([]);
  const [postDistricts, setPostDistricts] = useState<DistrictOption[]>([]);
  const [filterDistricts, setFilterDistricts] = useState<DistrictOption[]>([]);
  const [matchId, setMatchId] = useState<number | null>(null);
  const [selectedPostPitchId, setSelectedPostPitchId] = useState<number | null>(null);
  const [filters, setFilters] = useState<Filters>({ scope: 'home', city: '', district: '', from: '', to: '', position: '' });
  const [postCity, setPostCity] = useState('');
  const [postDistrict, setPostDistrict] = useState('');
  const [loading, setLoading] = useState(true);
  const [newPlayersFailed, setNewPlayersFailed] = useState(false);
  const [hasHomeLocation, setHasHomeLocation] = useState(true);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  const refresh = async (nextFilters: Filters = filters) => {
    setLoading(true);
    try {
      const query: Parameters<typeof dataService.socialFeed>[0] = {
        from: nextFilters.from || undefined,
        to: nextFilters.to || undefined,
        position: nextFilters.position || undefined,
        allTurkey: nextFilters.scope === 'turkey',
        city: nextFilters.scope === 'specific' ? nextFilters.city || undefined : undefined,
        district: nextFilters.scope === 'specific' ? nextFilters.district || undefined : undefined,
      };
      const memberQuery = {
        allTurkey: nextFilters.scope === 'turkey',
        city: nextFilters.scope === 'specific' ? nextFilters.city || undefined : undefined,
        district: nextFilters.scope === 'specific' ? nextFilters.district || undefined : undefined,
      };
      const [feedResult, newPlayersResult, pitchesResult, matchesResult, invitationsResult, meResult, provincesResult] = await Promise.allSettled([
        dataService.socialFeed(query), dataService.newPlayers(memberQuery), dataService.pitches(), dataService.ownMatches(),
        dataService.socialInvitations(), dataService.me(), dataService.provinces(),
      ]);
      if (feedResult.status === 'fulfilled') setPosts(feedResult.value);
      setNewPlayersFailed(newPlayersResult.status === 'rejected');
      if (newPlayersResult.status === 'fulfilled') setNewPlayers(newPlayersResult.value);
      if (pitchesResult.status === 'fulfilled') setPitches(pitchesResult.value);
      if (matchesResult.status === 'fulfilled') {
        setMatches(matchesResult.value);
        setMatchId(value => value ?? matchesResult.value.find(match => match.status === 'Open')?.id ?? null);
      }
      if (invitationsResult.status === 'fulfilled') setInvites(invitationsResult.value);
      if (meResult.status === 'fulfilled') setHasHomeLocation(Boolean(meResult.value.profile?.city));
      if (provincesResult.status === 'fulfilled') setProvinces(provincesResult.value);
      const failed = [feedResult, newPlayersResult, pitchesResult, matchesResult, invitationsResult, meResult, provincesResult]
        .some(result => result.status === 'rejected');
      setError(failed ? 'Bazı topluluk bilgileri yüklenemedi. Başarılı yüklenen saha ve ilanlar kullanılabilir.' : '');
    } catch {
      setError('Topluluk bilgileri yüklenemedi. Bağlantıyı kontrol edip yeniden deneyin.');
    } finally { setLoading(false); }
  };

  useEffect(() => { void refresh(); }, []);

  const loadDistrictOptions = async (city: string, setter: (districts: DistrictOption[]) => void) => {
    const province = provinces.find(item => item.name === city);
    if (!province) { setter([]); return; }
    try { setter(await dataService.districts(province.id)); }
    catch { setter([]); setError('İlçe listesi yüklenemedi.'); }
  };

  const changeFilterCity = async (city: string) => {
    setFilters(current => ({ ...current, city, district: '' }));
    await loadDistrictOptions(city, setFilterDistricts);
  };

  const publish = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    try {
      await dataService.createSocialPost({
        description: String(form.get('description')), city: postCity, district: postDistrict,
        pitchId: selectedPostPitchId,
        matchDateTime: new Date(String(form.get('date'))).toISOString(),
        missingPlayers: Number(form.get('missing')), positions: String(form.get('positions')),
        perPlayerFee: Number(form.get('fee')),
        contactPreference: form.get('share') === 'on' ? 'ShareEmailWithApprovedPlayers' : 'InAppOnly',
      });
      event.currentTarget.reset(); setPostCity(''); setPostDistrict(''); setPostDistricts([]); setSelectedPostPitchId(null);
      setMessage('İlan akışta paylaşıldı.'); await refresh();
    } catch { setError('İlan oluşturulamadı. İlçe, tarih ve saha saatini kontrol edin.'); }
  };

  const toggle = async (post: SocialPost, type: 'Like' | 'Interested') => {
    try { await dataService.setSocialInterest(post.id, type); await refresh(); }
    catch { setError('İlgi bildirimi tamamlanamadı. Kendi ilanına ilgi bildirilemez.'); }
  };

  const searchPlayers = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    try { setPlayers(await dataService.socialPlayers(String(form.get('search')))); }
    catch { setError('Oyuncu araması başarısız oldu.'); }
  };

  const selectPostPitch = async (id: number | null) => {
    setSelectedPostPitchId(id);
    const pitch = pitches.find(item => item.id === id);
    if (!pitch) return;
    setPostCity(pitch.city); setPostDistrict(pitch.district);
    await loadDistrictOptions(pitch.city, setPostDistricts);
  };

  return <section className="page community-page">
    <div className="eyebrow">OYUNCULARI BULUŞTUR</div><h1>Topluluk</h1>
    <p className="lead">Maç ilanlarını keşfet, oyuncu bul ve sahaya birlikte çıkın.</p>
    {error && <p className="error" role="alert">{error}</p>}
    {message && <p className="success" role="status">{message}</p>}
    {!hasHomeLocation && !loading && <div className="location-notice" role="status"><i className="pi pi-map-marker" /><span><b>İlini seçerek yakın oyuncuları öne çıkar.</b><small>Konumun kayıtlı değil. Profilini tamamlayabilir veya filtrelerden “Tüm Türkiye” seçebilirsin.</small></span><Link to="/profile">Profili tamamla <i className="pi pi-arrow-right" /></Link></div>}

    <div className="community-layout">
      <main>
        <Card title="Maç daveti paylaş">
          <form className="auth-form" onSubmit={publish}>
            <label>Açıklama<InputText name="description" maxLength={500} required placeholder="Cumartesi akşamı 2 oyuncu arıyoruz…" /></label>
            <div className="form-grid">
              <label>İl<Dropdown value={postCity} options={provinces.map(province => ({ label: province.name, value: province.name }))} onChange={event => { setPostCity(event.value); setPostDistrict(''); void loadDistrictOptions(event.value, setPostDistricts); }} placeholder="İl seç" required /></label>
              <label>İlçe<Dropdown value={postDistrict} options={postDistricts.map(district => ({ label: district.name, value: district.name }))} onChange={event => setPostDistrict(event.value)} placeholder={postCity ? 'İlçe seç' : 'Önce il seç'} disabled={!postCity} required /></label>
            </div>
            <label>Saha (isteğe bağlı)<Dropdown name="pitchId" value={selectedPostPitchId} options={pitches.map(pitch => ({ label: `${pitch.name} · ${pitch.city}/${pitch.district}`, value: pitch.id }))} onChange={event => void selectPostPitch(event.value ?? null)} placeholder="Saha seçmeden devam et" showClear />
              {!loading && pitches.length === 0 && <small className="muted">Henüz yöneticiler tarafından eklenip onaylanmış saha yok. Onaylanan uygulama sahaları burada listelenir.</small>}
            </label>
            <label>Tarih ve saat<InputText name="date" type="datetime-local" required /></label>
            <div className="form-grid"><label>Eksik oyuncu<InputText name="missing" type="number" min={1} max={29} defaultValue={5} required /></label><label>Kişi başı ücret (₺)<InputText name="fee" type="number" min={0} step="0.01" defaultValue={0} required /></label></div>
            <label>Aranan mevki(ler)<InputText name="positions" maxLength={160} required placeholder="Defans, Orta saha" /></label>
            <label className="check-label"><input type="checkbox" name="share" /> E-posta adresim, maç kadrosuna onaylanan oyuncularla paylaşılabilir</label>
            <Button type="submit" label="Akışta paylaş" icon="pi pi-send" />
          </form>
        </Card>

        <Card title="Akış filtreleri">
          <form className="community-filters" onSubmit={event => { event.preventDefault(); void refresh(filters); }}>
            <label>Arama alanı<Dropdown value={filters.scope} options={[{ label: 'İlim', value: 'home' }, { label: 'Tüm Türkiye', value: 'turkey' }, { label: 'Belirli il / ilçe', value: 'specific' }]} onChange={event => { const next = { ...filters, scope: event.value as Scope, city: '', district: '' }; setFilters(next); setFilterDistricts([]); }} /></label>
            {filters.scope === 'specific' && <>
              <label>İl<Dropdown value={filters.city} options={provinces.map(province => ({ label: province.name, value: province.name }))} onChange={event => void changeFilterCity(event.value)} placeholder="İl seç" /></label>
              <label>İlçe<Dropdown value={filters.district} options={filterDistricts.map(district => ({ label: district.name, value: district.name }))} onChange={event => setFilters(current => ({ ...current, district: event.value }))} placeholder={filters.city ? 'Tüm ilçeler' : 'Önce il seç'} disabled={!filters.city} showClear /></label>
            </>}
            <label>Başlangıç<InputText aria-label="Başlangıç tarihi" type="date" value={filters.from} onChange={event => setFilters({ ...filters, from: event.target.value })} /></label>
            <label>Bitiş<InputText aria-label="Bitiş tarihi" type="date" value={filters.to} onChange={event => setFilters({ ...filters, to: event.target.value })} /></label>
            <label>Mevki<InputText aria-label="Mevki" placeholder="Örn. Defans" value={filters.position} onChange={event => setFilters({ ...filters, position: event.target.value })} /></label>
            <Button type="submit" label="Filtrele" icon="pi pi-filter" />
          </form>
        </Card>

        <Card title="Yeni oyuncular">
          <p className="muted new-player-intro">Son 30 günde katılan oyuncuları keşfet ve açık maçına davet et.</p>
          {loading ? <div className="new-player-empty"><i className="pi pi-spin pi-spinner" /><span>Yeni oyuncular yükleniyor…</span></div> : newPlayersFailed ? <div className="new-player-empty"><i className="pi pi-exclamation-circle" /><span><b>Yeni oyuncular yüklenemedi</b><small>Bağlantıyı kontrol edip tekrar dene.</small><Button text size="small" label="Yeniden dene" onClick={() => void refresh()} /></span></div> : newPlayers.length > 0 ? <div className="new-player-grid">{newPlayers.map(player => {
            const name = `${player.firstName} ${player.lastName}`;
            return <article className="new-player-card" key={player.id}>
              <div className="new-player-heading">
                <span className="new-player-avatar">{player.avatarUrl ? <img src={player.avatarUrl} alt={`${name} profil görseli`} /> : name[0]}</span>
                <div><b>{name}</b><Tag value="Yeni oyuncu" severity="success" /></div>
              </div>
              <p className="new-player-location"><i className="pi pi-map-marker" />{player.city ? `${player.city}${player.district ? ` · ${player.district}` : ''}` : 'Konum belirtmedi'}</p>
              <details className="new-player-profile"><summary>Profili incele</summary>
                <p>{player.bio || 'Henüz biyografi eklememiş.'}</p>
                <small>Kaleci {player.goalkeeperStar}/5 · Defans {player.defenderStar}/5 · Orta saha {player.midfielderStar}/5 · Forvet {player.forwardStar}/5</small>
              </details>
              <Button size="small" icon="pi pi-user-plus" label="Maça davet et" disabled={!matchId} onClick={async () => {
                if (matchId === null) return;
                try { await dataService.invitePlayer(matchId, player.id); setMessage(`${name} için davet isteği gönderildi; kabul veya reddedebilir.`); }
                catch { setError('Davet gönderilemedi. Maçını kontrol et; bu oyuncuya daha önce davet gönderilmiş olabilir.'); }
              }} />
              {matchId === null && <small className="muted">Davet için sağ bölümden önce açık bir maç seç.</small>}
            </article>;
          })}</div> : <div className="new-player-empty"><i className="pi pi-users" /><span><b>Bu konumda yeni oyuncu yok</b><small>Yeni kayıt olan ve toplulukta görünmeyi seçen oyuncular burada görünür. Başka iller için arama kapsamını “Tüm Türkiye” yapabilirsin.</small></span></div>}
        </Card>

        <div className="social-feed" aria-live="polite">
          {loading && <Card><div className="empty-state"><span className="empty-icon"><i className="pi pi-spin pi-spinner" /></span><p>İlanlar yükleniyor…</p></div></Card>}
          {!loading && posts.map(post => <Card key={post.id} className="social-post">
            <div className="social-author"><span className="new-player-avatar">{post.avatarUrl ? <img src={post.avatarUrl} alt="" loading="lazy" /> : post.owner[0]}</span><div><b>{post.owner}</b><small>{post.sharedMatches} ortak maç</small></div><button className="profile-peek" type="button" onClick={() => document.getElementById(`profile-${post.id}`)?.toggleAttribute('open')}>Profili gör</button></div>
            <details id={`profile-${post.id}`} className="social-profile"><summary className="sr-only">{post.owner} profili ve mevki yıldızları</summary><p>Kaleci {post.goalkeeperStar}/5 · Defans {post.defenderStar}/5 · Orta saha {post.midfielderStar}/5 · Forvet {post.forwardStar}/5 · {post.sharedMatches} tamamlanmış ortak maç</p></details>
            <p>{post.description}</p>
            <div className="post-details"><span>{post.pitch ? `${post.pitch} · ` : ''}{post.city}, {post.district}</span><span>{new Date(post.matchDateTime).toLocaleString('tr-TR')}</span><span>{post.missingPlayers} eksik oyuncu</span><span>₺{post.perPlayerFee.toFixed(2)} / kişi</span><span>{post.requestedPosition}</span><Tag value={post.status} severity="success" /></div>
            <div className="post-actions"><Button text icon="pi pi-heart" label={String(post.likes)} aria-label={`Beğeni ${post.likes}`} severity={post.likedByMe ? 'danger' : 'secondary'} onClick={() => void toggle(post, 'Like')} /><Button text icon="pi pi-star" label={`İlgileniyorum ${post.interested}`} severity={post.markedInterestedByMe ? 'success' : 'secondary'} onClick={() => void toggle(post, 'Interested')} /><Button label="Katılma isteği" icon="pi pi-user-plus" onClick={async () => { try { await dataService.join(post.matchId, post.requestedPosition.split(',')[0].trim(), 'Topluluk ilanından katılma isteği'); setMessage('Katılma isteği gönderildi.'); } catch { setError('İstek gönderilemedi veya bu maça daha önce başvurdun.'); } }} />{post.contactPreference === 'ShareEmailWithApprovedPlayers' && <Button text label="İletişim" icon="pi pi-envelope" onClick={async () => { try { const result = await dataService.shareEmail(post.id); setMessage(`İlan sahibinin e-postası: ${result.email}`); } catch { setError('E-posta yalnızca açık izinle ve maç kadrosuna alınan oyunculara gösterilir.'); } }} />}</div>
          </Card>)}
          {!loading && posts.length === 0 && <Card><div className="empty-state"><span className="empty-icon"><i className="pi pi-users" /></span><b>Bu aramada açık ilan yok</b><p>Arama alanını genişlet veya tarih ve mevki filtrelerini değiştir.</p><Button label="Tüm Türkiye ilanlarını göster" icon="pi pi-globe" outlined onClick={() => { const next = { ...filters, scope: 'turkey' as const, city: '', district: '' }; setFilters(next); void refresh(next); }} /></div></Card>}
        </div>
      </main>

      <aside>
        <Card title="Oyuncu davet et">
          <form className="community-form" onSubmit={searchPlayers}><InputText name="search" placeholder="Oyuncu adıyla ara" aria-label="Oyuncu adıyla ara" /><Button type="submit" label="Ara" icon="pi pi-search" /></form>
          <Dropdown className="full-width" value={matchId} onChange={event => setMatchId(event.value)} options={matches.filter(match => match.status === 'Open').map(match => ({ label: `${match.pitch ?? 'Maç'} · ${new Date(match.matchDateTime).toLocaleDateString('tr-TR')}`, value: match.id }))} placeholder="Maç seç" />
          {players.map(player => <div className="data-row" key={player.id}>{player.avatarUrl && <span className="new-player-avatar"><img src={player.avatarUrl} alt="" loading="lazy" /></span>}<div style={{flex:1}}><Link to={'/profile?player='+player.id}>{player.firstName} {player.lastName}</Link><small>{player.sharedMatches} ortak maç</small></div><Button size="small" icon="pi pi-user-plus" aria-label={`${player.firstName} ${player.lastName} oyuncusunu davet et`} disabled={!matchId} onClick={async () => { try { await dataService.invitePlayer(matchId!, player.id); setMessage('Oyuncu davet edildi.'); } catch { setError('Davet gönderilemedi veya bu oyuncu daha önce davet edilmiş.'); } }} /></div>)}
          {players.length === 0 && <p className="muted community-hint">Davet etmek istediğin oyuncuyu ada göre ara.</p>}
        </Card>
        <Card title="Gelen davetler">
          {invites.filter(invite => invite.status === 'Pending').map(invite => <div className="data-row" key={invite.id}><div><b>{invite.inviter}</b><small>{invite.city}, {invite.district} · {new Date(invite.matchDateTime).toLocaleString('tr-TR')}</small></div><div className="row-actions"><Button size="small" icon="pi pi-check" aria-label="Daveti kabul et" onClick={async () => { try { await dataService.decideInvitation(invite.id, true); setMessage('Davet kabul edildi.'); await refresh(); } catch { setError('Kadro dolmuş olabilir.'); } }} /><Button size="small" severity="danger" icon="pi pi-times" aria-label="Daveti reddet" onClick={async () => { try { await dataService.decideInvitation(invite.id, false); await refresh(); } catch { setError('Davet güncellenemedi.'); } }} /></div></div>)}
          {invites.every(invite => invite.status !== 'Pending') && <div className="empty-state"><span className="empty-icon"><i className="pi pi-envelope" /></span><p>Bekleyen oyuncu davetin yok.</p></div>}
        </Card>
      </aside>
    </div>
  </section>;
}
