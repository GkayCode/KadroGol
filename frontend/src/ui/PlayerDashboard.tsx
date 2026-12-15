import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Card } from 'primereact/card';
import { dataService } from '../services/api';

const positions = [
  ['Kaleci', 'goalkeeperStar'], ['Defans', 'defenderStar'],
  ['Orta saha', 'midfielderStar'], ['Forvet', 'forwardStar'],
] as const;

type Match = Awaited<ReturnType<typeof dataService.upcoming>>[number];

function MatchList({ matches, empty, link }: { matches: Match[]; empty: string; link: string }) {
  if (!matches.length) return <div className="empty-state"><span className="empty-icon"><i className="pi pi-calendar" /></span><p>{empty}</p><Link to={link} className="text-action">Maçlara göz at <i className="pi pi-arrow-right" /></Link></div>;
  return <div className="dashboard-match-list">{matches.map(match => <div className="dashboard-match" key={match.matchId}>
    <span className="match-date-icon"><i className="pi pi-calendar" /></span>
    <div><strong>{match.pitch ?? 'Halı saha maçı'}</strong><time dateTime={match.matchDateTime}>{new Date(match.matchDateTime).toLocaleString('tr-TR')}</time></div>
    <i className="pi pi-angle-right match-arrow" />
  </div>)}</div>;
}

function loadDashboard() {
  return Promise.all([dataService.upcoming(), dataService.history(), dataService.me()]);
}

export function PlayerDashboard() {
  const [data, setData] = useState<Awaited<ReturnType<typeof loadDashboard>>>();
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let active = true;
    loadDashboard().then(result => {
      if (active) setData(result);
    }).catch(() => {
      if (active) setFailed(true);
    });
    return () => { active = false; };
  }, []);

  const profile = data?.[2].profile;

  return <section className="page dashboard-page">
    {failed && <p className="error" role="alert">Panel bilgileri yüklenemedi. Bağlantını kontrol edip sayfayı yenile.</p>}
    {!failed && !data && <div className="dashboard-loading" role="status"><i className="pi pi-spin pi-spinner" /> Panel bilgileri yükleniyor…</div>}
    {data && <>
      <div className="dashboard-hero"><div><div className="eyebrow">HAZIR MISIN?</div><h1>Selam {data[2].firstName},<br />takımını tamamla.</h1><p>{data[2].profile?.city ? `${data[2].profile.city} ilindeki maçları keşfet.` : 'İlini seç, sana yakın maçları öne çıkar.'}</p><div className="hero-actions"><Link to="/matches" className="hero-button"><i className="pi pi-search" /> Maç bul</Link><Link to="/community" className="hero-button hero-button-light"><i className="pi pi-users" /> Topluluğa katıl</Link>{!data[2].profile?.city && <Link to="/profile" className="hero-button hero-button-light"><i className="pi pi-map-marker" /> İlini seç</Link>}</div></div><div className="hero-ball" aria-hidden="true"><span>⚽</span><small>OYUN<br />BAŞLASIN</small></div></div>
      <div className="dashboard-summary"><div><span className="summary-icon green"><i className="pi pi-calendar" /></span><div><small>Yaklaşan maç</small><b>{data[0].length}</b></div></div><div><span className="summary-icon lime"><i className="pi pi-flag" /></span><div><small>Tamamlanan maç</small><b>{data[1].matches.length}</b></div></div><Link to="/organize" className="summary-create"><i className="pi pi-plus-circle" /><span><b>Maçını organize et</b><small>Ekibini sen kur</small></span><i className="pi pi-arrow-up-right" /></Link></div>
      <div className="dashboard-content"><div className="dashboard-primary"><Card className="dashboard-panel"><div className="panel-heading"><div><div className="eyebrow">TAKVİMİN</div><h2>Yaklaşan maçlar</h2></div><Link to="/matches">Maç keşfet <i className="pi pi-arrow-right" /></Link></div><MatchList matches={data[0].slice(0, 4)} empty="Henüz planlı bir maçın yok. İlk maçını keşfet." link="/matches" /></Card><Card className="dashboard-panel"><div className="panel-heading"><div><div className="eyebrow">SAHA HATIRALARI</div><h2>Son maçların</h2></div><Link to="/profile">Tüm geçmiş <i className="pi pi-arrow-right" /></Link></div><MatchList matches={data[1].matches.slice(0, 3)} empty="Tamamladığın maçlar burada görünecek." link="/matches" /></Card></div><Card className="dashboard-panel player-stats-panel"><div className="eyebrow">OYUNCU KARTIN</div><h2>Mevki yıldızların</h2><p className="muted">Kendini tanıt, sana uygun maçları bul.</p>{profile && <div className="player-stats">{positions.map(([label, field]) => <div className="player-stat" key={field}><div><span>{label}</span><b>{profile[field]}<small>/5</small></b></div><meter min={0} max={5} value={profile[field]} aria-label={`${label}: ${profile[field]} üzerinden 5`} /></div>)}</div>}<Link to="/profile" className="profile-action">Oyuncu profilini düzenle <i className="pi pi-arrow-right" /></Link></Card></div>
    </>}
  </section>;
}
