import { useState } from 'react';
import { Link } from 'react-router-dom';
import './public.css';

export function Brand() {
  return <Link className="kg-brand" to="/"><img src="/logo.png" alt="" /><span>Kadro<b>Gol</b></span></Link>;
}

const features = [
  ['search', 'Halı Saha Maçı Bul', 'Konumuna, müsait olduğun güne ve mevkine göre maç ara.'],
  ['calendar-plus', 'Maç Oluştur', 'Sahayı ve saati seç, kişi başı ücreti belirle.'],
  ['users', 'Takımına Oyuncu Bul', 'Eksik mevkiler için ilan ver, takımına uygun oyuncuları davet et.'],
  ['map-marker', 'Saha Rezervasyonu', 'Halı sahaları incele, uygun saat için rezervasyon talebi gönder.'],
  ['building', 'İşletme Yönetimi', 'Saha bilgilerini güncelle, rezervasyonları ve gelirleri takip et.'],
];
const questions = [
  ['Takımım olmadan maça katılabilir miyim?', 'Evet. Maç Bul ekranında sana uygun maçı seçip oynayacağın mevki için katılım isteği gönderebilirsin.'],
  ['Eksik oyuncuyu nasıl bulurum?', 'Toplulukta maçın yerini, saatini ve aradığın mevkileri paylaş. Gelen istekleri inceleyip kadrona uygun oyuncuları onayla.'],
  ['Rezervasyonum ne zaman kesinleşir?', 'Talebini saha işletmesi onayladığında kesinleşir. Durumunu panelinden takip edebilirsin.'],
  ['Halı sahamı nasıl eklerim?', 'Halı saha işletmesi hesabı aç. Saha yönetimi ekranından tesis bilgilerini girerek onaya gönder.'],
];
const links = [['anasayfa','Ana Sayfa'],['ozellikler','Özellikler'],['nasil','Nasıl Çalışır'],['hakkimizda','Hakkımızda']];

export function Landing({ home }: { home: string | null }) {
  const [open, setOpen] = useState(false);
  return <div className="kg" id="anasayfa">
    <header><div className="wrap">
      <Brand />
      <nav className={open ? 'expanded' : ''} aria-label="Site menüsü">
        {links.map(([id, label]) => <a key={id} href={'#'+id} onClick={() => setOpen(false)}>{label}</a>)}
      </nav>
      <div className="actions">{home ? <Link className="cta" to={home}>Uygulamaya Git</Link> :
        <><Link to="/giris">Giriş Yap</Link><Link className="cta" to="/kayit">Kayıt Ol <i className="pi pi-arrow-up-right" /></Link></>}
        <button aria-label="Menü" aria-expanded={open} onClick={() => setOpen(!open)}><i className={open ? 'pi pi-times' : 'pi pi-bars'} /></button>
      </div>
    </div></header>
    <main>
      <section className="hero"><div className="wrap">
        <div className="eyebrow">Halı saha platformu</div>
        <h1>Eksik oyuncu<br/>kalmasın, <em>maçın<br/>yarıda kalmasın!</em></h1>
        <p>Yakınındaki maçları keşfet, takımına oyuncu bul ve halı sahanı ayırt. Hepsi KadroGol’de.</p>
        <div className="actions">
          <Link className="cta" to={home ?? '/kayit'}>{home ? 'Panelimi Aç' : 'Hemen Başla'} <i className="pi pi-arrow-right" /></Link>
          <a className="outline" href="#nasil"><i className="pi pi-play-circle" /> Nasıl Çalışır?</a>
        </div>
      </div></section>
      <section id="ozellikler" className="wrap features" aria-label="Özellikler">
        {features.map(([icon,title,body]) => <article key={title}><i className={'pi pi-'+icon}/><h2>{title}</h2><p>{body}</p></article>)}
      </section>
      <section id="nasil"><div className="wrap split">
        <img src="/saha.jpg" loading="lazy" alt="Akşam ışıklarında İstanbul’da bir halı saha maçı" />
        <div><div className="eyebrow">Nasıl çalışır?</div><h2>Üç adımda sahadasın.</h2>
          <ol><li>Oyuncu hesabını aç, profilini ve konumunu tamamla.</li>
          <li>Yakındaki bir maça katılım isteği gönder veya kendi maçını oluştur.</li>
          <li>Onayları panelinden takip et, takımınla sahada buluş.</li></ol>
          <Link to={home ?? '/kayit'}>Sahaya çık <i className="pi pi-arrow-right" /></Link>
        </div>
      </div></section>
      <section id="hakkimizda" className="wrap split">
        <div><div className="eyebrow">Hakkımızda</div><h2>Bir kişi eksik diye<br/>maç iptal olmasın.</h2>
          <p>KadroGol, maç arayan oyuncuları, kadrosunu tamamlamak isteyen takımları ve halı saha işletmelerini bir araya getirir.</p>
          {!home && <Link to="/kayit?tur=isletme">İşletme hesabı aç <i className="pi pi-arrow-right" /></Link>}
        </div>
        <div><h2>Sıkça sorulan sorular</h2>{questions.map(([q,a]) => <details key={q}><summary>{q}</summary><p>{a}</p></details>)}</div>
      </section>
    </main>
    <footer><div className="wrap"><Brand/><a href="mailto:iletisim@kadrogol.com"><i className="pi pi-envelope" /> İletişim · iletisim@kadrogol.com</a><a href="#anasayfa">Başa dön ↑</a></div></footer>
  </div>;
}
