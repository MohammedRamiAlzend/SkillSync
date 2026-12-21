import React, { useCallback, useEffect, useMemo, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import {
  api, ApiError, getToken, setToken,
  type AbuseFlagDto, type AdminInsightsDto, type AdminStatsDto, type AdminUserDto,
  type DiscoveryCardDto, type LandingDto, type MessageDto,
  type NotificationDto, type PublicProfileDto, type ReportDto, type RequestDetailDto,
  type RequestDto, type SkillDto, type SystemLogDto, type UserDto,
} from './api/client';
import { dict, type Lang } from './i18n/translations';
import { Avatar, Field, LogoMark, Modal, SkillChips, Stars, StatusBadge } from './components/ui';

type T = (typeof dict)['ar'];

export function money(amount: number | null, currency: string | null, lang: Lang, t: T): string {
  if (amount === null) return '';
  const formatted = new Intl.NumberFormat(lang === 'ar' ? 'ar-SY' : 'en-US',
    { maximumFractionDigits: amount % 1 === 0 ? 0 : 2 }).format(amount);
  return `${formatted} ${currency === 'Usd' ? t.usd : t.syp}`;
}

function CompensationLine({ r, lang, t }: { r: RequestDto; lang: Lang; t: T }) {
  return (
    <>
      {r.compensationType !== 'Exchange' && r.budgetAmount !== null && (
        <p className="exchange money-line"><b>{t.budget}:</b> {money(r.budgetAmount, r.budgetCurrency, lang, t)}
          {r.compensationType === 'Either' && <> · {t.compEither}</>}</p>
      )}
      {r.compensationType === 'Money' && r.budgetAmount === null && (
        <p className="exchange money-line"><b>{t.compMoney}</b></p>
      )}
      {r.exchangeOffer && r.compensationType !== 'Money' && (
        <p className="exchange"><b>{t.inExchange}:</b> {r.exchangeOffer}</p>
      )}
      {r.status === 'Open' && r.offerDeadlineUtc && (
        <p className={r.isBiddingOpen ? 'exchange deadline-line' : 'exchange deadline-closed'}>
          <b>{r.isBiddingOpen ? t.biddingOpenUntil : t.biddingClosed}:</b>{' '}
          {new Date(r.offerDeadlineUtc).toLocaleString(lang === 'ar' ? 'ar' : 'en')}
        </p>
      )}
    </>
  );
}

type View =
  | { name: 'discover' } | { name: 'matches' } | { name: 'open' }
  | { name: 'mine' } | { name: 'profile'; userId: string }
  | { name: 'myProfile' } | { name: 'request'; id: string }
  | { name: 'notifications' } | { name: 'admin' };

export default function App() {
  const [lang, setLang] = useState<Lang>(() => (localStorage.getItem('skillsync.lang') as Lang) || 'ar');
  const t = dict[lang];
  const [user, setUser] = useState<UserDto | null>(null);
  const [actions, setActions] = useState<string[]>([]);
  const [view, setView] = useState<View>({ name: 'discover' });
  const [skills, setSkills] = useState<SkillDto[]>([]);
  const [toast, setToast] = useState<string | null>(null);
  const [authOpen, setAuthOpen] = useState(false);
  const [unread, setUnread] = useState(0);

  useEffect(() => {
    document.documentElement.lang = lang;
    document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
    localStorage.setItem('skillsync.lang', lang);
  }, [lang]);

  const notify = useCallback((msg: string) => {
    setToast(msg);
    window.setTimeout(() => setToast(null), 3500);
  }, []);

  const fail = useCallback((e: unknown) => {
    notify(e instanceof ApiError ? e.message : t.error);
  }, [notify, t.error]);

  // OAuth callback return (2026-12-21): session arrives in the URL
  // fragment (#auth=<jwt>&actions=[...] or #authError=<message>).
  useEffect(() => {
    const hash = new URLSearchParams(window.location.hash.replace(/^#/, ''));
    const authError = hash.get('authError');
    const authToken = hash.get('auth');
    if (authError) {
      window.history.replaceState(null, '', window.location.pathname);
      notify(authError);
      return;
    }
    if (authToken) {
      setToken(authToken);
      localStorage.setItem('skillsync.actions', hash.get('actions') || '[]');
      window.history.replaceState(null, '', window.location.pathname);
    }
    if (!getToken()) return;
    api.me().then((me) => {
      setUser(me);
      setActions(JSON.parse(localStorage.getItem('skillsync.actions') || '[]'));
    }).catch(() => setToken(null));
  }, [notify]);

  // Live notifications over SignalR (2026-12-20): badge + toast, no refresh.
  useEffect(() => {
    if (!user) return;
    const base = (import.meta.env.VITE_API_BASE as string | undefined) ?? '';
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${base}/hubs/notifications`, { accessTokenFactory: () => getToken() ?? '' })
      .withAutomaticReconnect()
      .build();
    connection.on('notification', (n: { title: string }) => {
      setUnread((c) => c + 1);
      notify(n.title);
      window.dispatchEvent(new CustomEvent('skillsync:notification'));
    });
    connection.start().catch(() => undefined);
    return () => { connection.stop().catch(() => undefined); };
  }, [user, notify]);

  useEffect(() => {
    if (!user) return;
    api.skills().then(setSkills).catch(fail);
    api.notifications()
      .then((n) => setUnread(n.filter((x) => !x.isRead).length)).catch(() => undefined);
  }, [user, fail, view]);

  const onAuth = (token: string, u: UserDto, acts: string[]) => {
    setToken(token);
    localStorage.setItem('skillsync.actions', JSON.stringify(acts));
    setUser(u);
    setActions(acts);
    setAuthOpen(false);
    setView({ name: 'discover' });
  };

  const logout = () => {
    setToken(null);
    localStorage.removeItem('skillsync.actions');
    setUser(null);
    setActions([]);
    setView({ name: 'discover' });
  };

  const nav = (name: View['name'], label: string) => (
    <button className={view.name === name ? 'nav-btn active' : 'nav-btn'}
      onClick={() => setView({ name } as View)}>{label}</button>
  );

  return (
    <div className="app">
      <header className="topbar">
        <div className="brand" onClick={() => setView({ name: 'discover' })}>
          <span className="brand-mark" aria-hidden="true"><LogoMark size={42} reversed /></span>
          <div>
            <strong>SkillSync</strong>
            <small>{t.tagline}</small>
          </div>
        </div>
        {user && (
          <nav className="main-nav">
            {nav('discover', t.discover)}
            {nav('matches', t.matches)}
            {nav('open', t.openRequests)}
            {nav('mine', t.myRequests)}
            <button className={view.name === 'notifications' ? 'nav-btn active' : 'nav-btn'}
              onClick={() => setView({ name: 'notifications' })}>
              {t.notifications}{unread > 0 && <span className="dot">{unread}</span>}
            </button>
            {actions.includes('admin.viewStats') && nav('admin', t.admin)}
          </nav>
        )}
        <div className="top-actions">
          <button className="ghost-btn" onClick={() => setLang(lang === 'ar' ? 'en' : 'ar')}>
            {lang === 'ar' ? 'EN' : 'عربي'}
          </button>
          {user ? (
            <>
              <button className="user-chip" onClick={() => setView({ name: 'myProfile' })}>
                <Avatar user={user} size={32} /><span>{user.displayName}</span>
              </button>
              <button className="ghost-btn" onClick={logout}>{t.logout}</button>
            </>
          ) : (
            <button className="primary-btn" onClick={() => setAuthOpen(true)}>{t.login}</button>
          )}
        </div>
      </header>

      <main className="container">
        {!user && <Hero lang={lang} t={t} onStart={() => setAuthOpen(true)} />}
        {user && user.moderationStatus === 'PendingReview' && (
          <p className="pending-banner" role="status">{t.pendingReviewBanner}</p>
        )}
        {user && view.name === 'discover' && (
          <Discover lang={lang} t={t} skills={skills} fail={fail}
            openProfile={(id) => setView({ name: 'profile', userId: id })} />
        )}
        {user && view.name === 'matches' && (
          <Matches lang={lang} t={t} fail={fail}
            openProfile={(id) => setView({ name: 'profile', userId: id })} />
        )}
        {user && view.name === 'open' && (
          <OpenRequests lang={lang} t={t} skills={skills} fail={fail} notify={notify}
            openRequest={(id) => setView({ name: 'request', id })} />
        )}
        {user && view.name === 'mine' && (
          <MyRequests lang={lang} t={t} skills={skills} fail={fail} notify={notify}
            openRequest={(id) => setView({ name: 'request', id })} />
        )}
        {user && view.name === 'profile' && (
          <PublicProfile lang={lang} t={t} skills={skills} userId={view.userId}
            me={user} fail={fail} notify={notify}
            openRequest={(id) => setView({ name: 'request', id })} />
        )}
        {user && view.name === 'myProfile' && (
          <MyProfile lang={lang} t={t} skills={skills} me={user} fail={fail} notify={notify}
            onUserChange={setUser} />
        )}
        {user && view.name === 'request' && (
          <RequestDetail lang={lang} t={t} id={view.id} me={user} fail={fail} notify={notify}
            back={() => setView({ name: 'mine' })}
            openProfile={(id) => setView({ name: 'profile', userId: id })} />
        )}
        {user && view.name === 'notifications' && (
          <Notifications t={t} fail={fail}
            openRequest={(id) => setView({ name: 'request', id })} />
        )}
        {user && view.name === 'admin' && (
          <Admin lang={lang} t={t} fail={fail} notify={notify} />
        )}
      </main>

      <footer className="footer">
        SkillSync
        <small>{t.tagline}</small>
      </footer>

      {authOpen && <AuthModal t={t} onClose={() => setAuthOpen(false)} onAuth={onAuth} fail={fail} />}
      {toast && <div className="toast">{toast}</div>}
    </div>
  );
}


function Hero({ lang, t, onStart }: { lang: Lang; t: T; onStart: () => void }) {
  const [landing, setLanding] = useState<LandingDto | null>(null);
  useEffect(() => { api.landing().then(setLanding).catch(() => undefined); }, []);
  const ledger: [string, string, string, string][] = [
    [t.ledger1a, t.ledger1aCity, t.ledger1b, t.ledger1bCity],
    [t.ledger2a, t.ledger2aCity, t.ledger2b, t.ledger2bCity],
    [t.ledger3a, t.ledger3aCity, t.ledger3b, t.ledger3bCity],
  ];
  return (
    <section className="hero">
      <div className="hero-grid">
        <div>
          <p className="hero-kicker">{t.heroKicker}</p>
          <h1>{t.heroTitle}</h1>
          <p className="hero-text">{t.heroText}</p>
          <div className="hero-actions">
            <button className="primary-btn big" onClick={onStart}>{t.register}</button>
            <button className="ghost-btn" onClick={onStart}>{t.login}</button>
          </div>
          <p className="hero-demo">{t.demoHint}</p>
        </div>
        <div className="ledger" aria-label={t.ledgerTitle}>
          <div className="ledger-head"><span>{t.ledgerTitle}</span><span>{t.ledgerNote}</span></div>
          {ledger.map(([a, aCity, b, bCity], i) => (
            <div className="ledger-row" key={i}>
              <div><b>{a}</b><small>{aCity}</small></div>
              <span className="ledger-swap" aria-hidden="true"><LogoMark size={30} /></span>
              <div className="ledger-side-end"><b>{b}</b><small>{bCity}</small></div>
            </div>
          ))}
        </div>
      </div>
      {landing && (
        <>
          <div className="landing-stats" aria-label={t.stats}>
            <div><b>{landing.providersCount}</b><span>{t.landingProviders}</span></div>
            <div><b>{landing.skillsCount}</b><span>{t.landingSkills}</span></div>
            <div><b>{landing.openRequestsCount}</b><span>{t.landingOpen}</span></div>
            <div><b>{landing.completedCount}</b><span>{t.landingCompleted}</span></div>
          </div>
          <h2 className="landing-head">{t.featuredProviders}</h2>
          <div className="grid">
            {landing.featuredProviders.map((p, i) => (
              <article key={i} className="card person-card">
                <div className="person-head">
                  <div>
                    <b className="person-name">{p.displayName}</b>
                    <small className="muted">{p.professionalTitle || p.city} · {p.city}</small>
                  </div>
                  <span className="rating-chip">★ {p.averageRating} ({p.ratingsCount})</span>
                </div>
                <p className="exchange"><b>{t.offers}:</b> {p.offeredSkills.join('، ')}</p>
              </article>
            ))}
          </div>
          <h2 className="landing-head">{t.latestOpenRequests}</h2>
          <div className="list">
            {landing.openRequests.map((r, i) => (
              <article key={i} className="card request-card">
                <b>{r.title}</b>
                <p className="muted small">{r.skillNameAr} · {r.city}
                  {r.budgetAmount !== null && <> · {t.budget}: {money(r.budgetAmount, r.budgetCurrency, lang, t)}</>}
                </p>
              </article>
            ))}
          </div>
          <h2 className="landing-head">{t.browseCategories}</h2>
          <div className="chip-row">
            {landing.skillCategories.map((c) => <span key={c} className="chip">{c}</span>)}
          </div>
          <p className="landing-cta">
            <button className="primary-btn big" onClick={onStart}>{t.joinNow}</button>
          </p>
        </>
      )}
      <div className="how">
        <h2>{t.howItWorks}</h2>
        <div className="steps">
          {[t.step1, t.step2, t.step3, t.step4].map((step, i) => (
            <div className="step" key={i}>
              <span className="step-num">{String(i + 1).padStart(2, '0')}</span>
              <p>{step}</p>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}

function GoogleIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 48 48" aria-hidden="true">
      <path fill="#FFC107" d="M43.6 20.1H42V20H24v8h11.3C33.7 32.7 29.2 36 24 36c-6.6 0-12-5.4-12-12s5.4-12 12-12c3.1 0 5.8 1.2 8 3l5.7-5.7C34.3 6.1 29.3 4 24 4 13 4 4 13 4 24s9 20 20 20 20-9 20-20c0-1.3-.1-2.6-.4-3.9z"/>
      <path fill="#FF3D00" d="M6.3 14.7l6.6 4.8C14.7 15.1 19 12 24 12c3.1 0 5.8 1.2 8 3l5.7-5.7C34.3 6.1 29.3 4 24 4 16.3 4 9.7 8.3 6.3 14.7z"/>
      <path fill="#4CAF50" d="M24 44c5.2 0 9.9-2 13.4-5.2l-6.2-5.2C29.2 35.1 26.7 36 24 36c-5.2 0-9.6-3.3-11.3-7.9l-6.5 5C9.5 39.6 16.2 44 24 44z"/>
      <path fill="#1976D2" d="M43.6 20.1H42V20H24v8h11.3c-.8 2.2-2.2 4.2-4.1 5.6l6.2 5.2C36.9 39.2 44 34 44 24c0-1.3-.1-2.6-.4-3.9z"/>
    </svg>
  );
}

function GitHubIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 16 16" fill="currentColor" aria-hidden="true">
      <path d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27s1.36.09 2 .27c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.01 8.01 0 0 0 16 8c0-4.42-3.58-8-8-8z"/>
    </svg>
  );
}

function AuthModal({ t, onClose, onAuth, fail }: {
  t: T; onClose: () => void;
  onAuth: (token: string, u: UserDto, acts: string[]) => void;
  fail: (e: unknown) => void;
}) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [providers, setProviders] = useState<string[]>([]);
  useEffect(() => {
    api.externalProviders()
      .then((list) => setProviders(list.filter((x) => x.configured).map((x) => x.provider)))
      .catch(() => setProviders([]));
  }, []);
  const [form, setForm] = useState({ username: '', email: '', password: '', displayName: '', city: '' });
  const set = (k: string, v: string) => setForm({ ...form, [k]: v });
  const submit = async () => {
    try {
      const res = mode === 'login'
        ? await api.login({ usernameOrEmail: form.username, password: form.password })
        : await api.register(form);
      onAuth(res.token, res.user, res.actions);
    } catch (e) { fail(e); }
  };
  return (
    <Modal title={mode === 'login' ? t.login : t.register} onClose={onClose}>
      <div className="form">
        {providers.length > 0 && (
          <>
            <div className="oauth-row">
              {providers.includes('google') && (
                <button className="oauth-btn" onClick={() => {
                  window.location.href = api.externalStartUrl('google');
                }}>
                  <GoogleIcon />{t.loginWithGoogle}
                </button>
              )}
              {providers.includes('github') && (
                <button className="oauth-btn" onClick={() => {
                  window.location.href = api.externalStartUrl('github');
                }}>
                  <GitHubIcon />{t.loginWithGitHub}
                </button>
              )}
            </div>
            <div className="auth-divider"><span>{t.orWithAccount}</span></div>
          </>
        )}
        <Field label={t.username}>
          <input value={form.username} onChange={(e) => set('username', e.target.value)} dir="ltr" />
        </Field>
        {mode === 'register' && (
          <>
            <Field label={t.email}>
              <input value={form.email} onChange={(e) => set('email', e.target.value)} dir="ltr" type="email" />
            </Field>
            <Field label={t.displayName}>
              <input value={form.displayName} onChange={(e) => set('displayName', e.target.value)} />
            </Field>
            <Field label={t.city}>
              <input value={form.city} onChange={(e) => set('city', e.target.value)} />
            </Field>
          </>
        )}
        <Field label={t.password}>
          <input value={form.password} onChange={(e) => set('password', e.target.value)} type="password" dir="ltr" />
        </Field>
        <button className="primary-btn" onClick={submit}>
          {mode === 'login' ? t.login : t.register}
        </button>
        <button className="ghost-btn" onClick={() => setMode(mode === 'login' ? 'register' : 'login')}>
          {mode === 'login' ? `${t.noAccount} ${t.register}` : `${t.haveAccount} ${t.login}`}
        </button>
        <p className="muted small">{t.demoHint}</p>
      </div>
    </Modal>
  );
}

function SkeletonGrid() {
  return (
    <div className="skeleton-grid" aria-busy="true">
      {[0, 1, 2].map((i) => (
        <div className="skeleton" key={i}>
          <div className="skel-head">
            <div className="skel skel-avatar" />
            <div style={{ flex: 1 }}>
              <div className="skel skel-line short" />
              <div className="skel skel-line mid" style={{ marginTop: 8 }} />
            </div>
          </div>
          <div className="skel skel-line" />
          <div className="skel skel-line mid" />
        </div>
      ))}
    </div>
  );
}

function Empty({ t }: { t: T }) {
  return (
    <div className="empty">
      <b>{t.noResults}</b>
      <p>{t.noResultsHint}</p>
    </div>
  );
}

function PersonCard({ card, lang, t, openProfile }: {
  card: DiscoveryCardDto; lang: Lang; t: T; openProfile: (id: string) => void;
}) {
  const u = card.user;
  return (
    <article className="card person">
      <div className="person-head">
        <Avatar user={u} />
        <div>
          <h3>{u.displayName}</h3>
          <p className="muted">{u.city} · @{u.username}</p>
          <Stars value={u.averageRating} />
          <span className="muted small"> ({u.ratingsCount} {t.ratings} · {u.completedCount} {t.completed})</span>
        </div>
        {card.matchScore > 0 && (
          <span className="match-badge" title={t.matchScore}>{card.matchScore}</span>
        )}
      </div>
      {card.matchReason && <p className="match-reason">{card.matchReason}</p>}
      <p className="bio">{u.bio}</p>
      <div className="skill-rows">
        <div><span className="row-label">{t.offers}</span><SkillChips skills={card.offered} lang={lang} tone="offer" /></div>
        <div><span className="row-label">{t.wants}</span><SkillChips skills={card.wanted} lang={lang} tone="want" /></div>
      </div>
      <button className="primary-btn" onClick={() => openProfile(u.id)}>{t.viewProfile}</button>
    </article>
  );
}

function Discover({ lang, t, skills, fail, openProfile }: {
  lang: Lang; t: T; skills: SkillDto[]; fail: (e: unknown) => void;
  openProfile: (id: string) => void;
}) {
  const [cards, setCards] = useState<DiscoveryCardDto[] | null>(null);
  const [query, setQuery] = useState('');
  const [skillId, setSkillId] = useState('');
  const [city, setCity] = useState('');
  const [minRating, setMinRating] = useState('');
  const [suggestions, setSuggestions] = useState<SkillDto[]>([]);
  useEffect(() => {
    if (query.trim().length < 2) { setSuggestions([]); return; }
    const timer = window.setTimeout(() => {
      api.suggestSkills(query).then(setSuggestions).catch(() => setSuggestions([]));
    }, 200);
    return () => window.clearTimeout(timer);
  }, [query]);

  const load = useCallback(() => {
    const params = new URLSearchParams();
    if (query) params.set('query', query);
    if (skillId) params.set('skillId', skillId);
    if (city) params.set('city', city);
    if (minRating) params.set('minRating', minRating);
    api.discovery(params).then(setCards).catch(fail);
  }, [query, skillId, city, minRating, fail]);

  useEffect(() => { load(); }, [load]);

  return (
    <section>
      <div className="filters card">
        <div className="suggest-wrap">
          <input placeholder={t.searchPlaceholder} value={query}
            onChange={(e) => setQuery(e.target.value)} />
          {suggestions.length > 0 && (
            <div className="suggest-list" role="listbox">
              {suggestions.map((s) => (
                <button key={s.id} role="option" aria-selected="false"
                  onClick={() => { setSkillId(s.id); setQuery(''); setSuggestions([]); }}>
                  {lang === 'ar' ? s.nameAr : s.nameEn}
                  <small className="muted"> · {s.category}</small>
                </button>
              ))}
            </div>
          )}
        </div>
        <select value={skillId} onChange={(e) => setSkillId(e.target.value)}>
          <option value="">{t.allSkills}</option>
          {skills.map((s) => (
            <option key={s.id} value={s.id}>{lang === 'ar' ? s.nameAr : s.nameEn}</option>
          ))}
        </select>
        <input placeholder={t.city} value={city} onChange={(e) => setCity(e.target.value)} />
        <select value={minRating} onChange={(e) => setMinRating(e.target.value)}>
          <option value="">{t.minRating}: {t.any}</option>
          {[3, 4, 4.5].map((r) => <option key={r} value={r}>{r}+ ★</option>)}
        </select>
      </div>
      {cards === null ? <SkeletonGrid />
        : cards.length === 0 ? <Empty t={t} />
        : <div className="grid">{cards.map((c) => (
            <PersonCard key={c.user.id} card={c} lang={lang} t={t} openProfile={openProfile} />
          ))}</div>}
    </section>
  );
}

function Matches({ lang, t, fail, openProfile }: {
  lang: Lang; t: T; fail: (e: unknown) => void; openProfile: (id: string) => void;
}) {
  const [cards, setCards] = useState<DiscoveryCardDto[] | null>(null);
  useEffect(() => { api.matches().then(setCards).catch(fail); }, [fail]);
  return (
    <section>
      <h2 className="page-title">{t.matches}</h2>
      {cards === null ? <SkeletonGrid />
        : cards.length === 0 ? <Empty t={t} />
        : <div className="grid">{cards.map((c) => (
            <PersonCard key={c.user.id} card={c} lang={lang} t={t} openProfile={openProfile} />
          ))}</div>}
    </section>
  );
}

function RequestCard({ r, lang, t, openRequest }: {
  r: RequestDto; lang: Lang; t: T; openRequest: (id: string) => void;
}) {
  return (
    <article className="card request" onClick={() => openRequest(r.id)}>
      <div className="request-head">
        <h3>{r.title}</h3>
        <StatusBadge status={r.status} t={t} />
      </div>
      <p className="muted small">
        {lang === 'ar' ? r.skillNameAr : r.skillNameEn} · {r.city} · {t.by} {r.requesterName}
        {r.providerName && <> · {t.provider}: {r.providerName}</>}
        {' '}· {r.offersCount} {t.offersCount}
      </p>
      <p>{r.description}</p>
      <CompensationLine r={r} lang={lang} t={t} />
    </article>
  );
}

function OpenRequests({ lang, t, skills, fail, openRequest }: {
  lang: Lang; t: T; skills: SkillDto[]; fail: (e: unknown) => void;
  notify: (m: string) => void; openRequest: (id: string) => void;
}) {
  const [list, setList] = useState<RequestDto[] | null>(null);
  const [skillId, setSkillId] = useState('');
  const [city, setCity] = useState('');
  const load = useCallback(() => {
    const params = new URLSearchParams();
    if (skillId) params.set('skillId', skillId);
    if (city) params.set('city', city);
    api.openRequests(params).then(setList).catch(fail);
  }, [skillId, city, fail]);
  useEffect(() => { load(); }, [load]);
  return (
    <section>
      <div className="filters card">
        <select value={skillId} onChange={(e) => setSkillId(e.target.value)}>
          <option value="">{t.allSkills}</option>
          {skills.map((s) => (
            <option key={s.id} value={s.id}>{lang === 'ar' ? s.nameAr : s.nameEn}</option>
          ))}
        </select>
        <input placeholder={t.city} value={city} onChange={(e) => setCity(e.target.value)} />
      </div>
      {list === null ? <SkeletonGrid />
        : list.length === 0 ? <Empty t={t} />
        : <div className="list">{list.map((r) => (
            <RequestCard key={r.id} r={r} lang={lang} t={t} openRequest={openRequest} />
          ))}</div>}
    </section>
  );
}

function NewRequestModal({ lang, t, skills, target, onClose, onCreated, fail }: {
  lang: Lang; t: T; skills: SkillDto[];
  target?: { id: string; name: string } | null;
  onClose: () => void; onCreated: (id: string) => void; fail: (e: unknown) => void;
}) {
  const [form, setForm] = useState({ skillId: '', title: '', description: '', exchangeOffer: '', city: '', compensationType: 'Exchange', budgetAmount: '', budgetCurrency: 'Syp', offerDeadline: '' });
  const set = (k: string, v: string) => setForm({ ...form, [k]: v });
  const submit = async () => {
    try {
      const created = await api.createRequest({
        skillId: form.skillId || skills[0]?.id, title: form.title,
        description: form.description, exchangeOffer: form.exchangeOffer, city: form.city,
        targetProviderId: target?.id ?? null,
        compensationType: form.compensationType,
        budgetAmount: form.budgetAmount ? Number(form.budgetAmount) : null,
        budgetCurrency: form.budgetAmount ? form.budgetCurrency : null,
        offerDeadlineUtc: form.offerDeadline ? new Date(form.offerDeadline).toISOString() : null,
      });
      onCreated(created.id);
    } catch (e) { fail(e); }
  };
  return (
    <Modal title={target ? `${t.requestService}: ${target.name}` : t.newRequest} onClose={onClose}>
      <div className="form">
        <Field label={t.skill}>
          <select value={form.skillId} onChange={(e) => set('skillId', e.target.value)}>
            {skills.map((s) => (
              <option key={s.id} value={s.id}>{lang === 'ar' ? s.nameAr : s.nameEn}</option>
            ))}
          </select>
        </Field>
        <Field label={t.title}><input value={form.title} onChange={(e) => set('title', e.target.value)} /></Field>
        <Field label={t.description}>
          <textarea rows={3} value={form.description} onChange={(e) => set('description', e.target.value)} />
        </Field>
        <Field label={t.compensationType}>
          <select value={form.compensationType} onChange={(e) => set('compensationType', e.target.value)}>
            <option value="Exchange">{t.compExchange}</option>
            <option value="Money">{t.compMoney}</option>
            <option value="Either">{t.compEither}</option>
          </select>
        </Field>
        {form.compensationType !== 'Money' && (
          <Field label={t.exchangeOffer}>
            <input value={form.exchangeOffer} onChange={(e) => set('exchangeOffer', e.target.value)} />
          </Field>
        )}
        {form.compensationType !== 'Exchange' && (
          <div className="inline-fields">
            <Field label={t.budget}>
              <input type="number" min="0" inputMode="numeric" value={form.budgetAmount}
                onChange={(e) => set('budgetAmount', e.target.value)} />
            </Field>
            <Field label={t.currency}>
              <select value={form.budgetCurrency} onChange={(e) => set('budgetCurrency', e.target.value)}>
                <option value="Syp">{t.syp}</option>
                <option value="Usd">{t.usd}</option>
              </select>
            </Field>
          </div>
        )}
        {form.compensationType !== 'Exchange' && <p className="paid-note">{t.paidOutside}</p>}
        <Field label={t.city}><input value={form.city} onChange={(e) => set('city', e.target.value)} /></Field>
        <Field label={t.offerDeadline}>
          <input type="datetime-local" value={form.offerDeadline}
            onChange={(e) => set('offerDeadline', e.target.value)} />
        </Field>
        <p className="paid-note">{t.sealedOffersNote}</p>
        <button className="primary-btn" onClick={submit}>{t.create}</button>
      </div>
    </Modal>
  );
}

function MyRequests({ lang, t, skills, fail, notify, openRequest }: {
  lang: Lang; t: T; skills: SkillDto[]; fail: (e: unknown) => void;
  notify: (m: string) => void; openRequest: (id: string) => void;
}) {
  const [list, setList] = useState<RequestDto[] | null>(null);
  const [creating, setCreating] = useState(false);
  const load = useCallback(() => { api.myRequests().then(setList).catch(fail); }, [fail]);
  useEffect(() => { load(); }, [load]);
  return (
    <section>
      <div className="page-head">
        <h2 className="page-title">{t.myRequests}</h2>
        <button className="primary-btn" onClick={() => setCreating(true)}>+ {t.newRequest}</button>
      </div>
      {list === null ? <SkeletonGrid />
        : list.length === 0 ? <Empty t={t} />
        : <div className="list">{list.map((r) => (
            <RequestCard key={r.id} r={r} lang={lang} t={t} openRequest={openRequest} />
          ))}</div>}
      {creating && (
        <NewRequestModal lang={lang} t={t} skills={skills} fail={fail}
          onClose={() => setCreating(false)}
          onCreated={(id) => { setCreating(false); notify(t.success); openRequest(id); }} />
      )}
    </section>
  );
}

const SECTION_KEYS = ['about', 'skills', 'portfolio', 'experience', 'ratings'];
const PALETTE = ['#173f35', '#0e2c24', '#a97a24', '#7c2d12', '#1e3a5f', '#5b21b6', '#9d174d', '#334155'];

function sectionLabel(key: string, t: T): string {
  return ({
    about: t.sectionAbout, skills: t.sectionSkills, portfolio: t.sectionPortfolio,
    experience: t.sectionExperience, ratings: t.sectionRatings,
  } as Record<string, string>)[key] ?? key;
}

/// The public profile as customers see it — section order, hidden sections,
/// accent colour and cover come from the owner's customization. Also used as
/// the live preview inside the editor (draft overrides the saved layout).
function ProfileSections({ profile, lang, t, fail, draft }: {
  profile: PublicProfileDto; lang: Lang; t: T; fail: (e: unknown) => void;
  draft?: { order: string[]; hidden: string[]; accent: string; cover: string; title: string };
}) {
  const u = profile.user;
  const layout = profile.layout;
  const order = draft?.order ?? layout?.sectionOrder ?? SECTION_KEYS;
  const hidden = draft?.hidden ?? layout?.hiddenSections ?? [];
  const accent = draft?.accent ?? layout?.accentColor ?? u.accentColor;
  const cover = draft?.cover ?? layout?.coverImageUrl ?? u.coverImageUrl;
  const title = draft?.title ?? u.professionalTitle;

  const sections: Record<string, React.ReactNode> = {
    about: u.bio ? (
      <div key="about" className="profile-section">
        <h3>{t.sectionAbout}</h3>
        <p className="bio">{u.bio}</p>
      </div>
    ) : null,
    skills: (
      <div key="skills" className="profile-section">
        <h3>{t.sectionSkills}</h3>
        <div className="skill-rows">
          <div><span className="row-label">{t.offers}</span>
            <SkillChips skills={profile.offered} lang={lang} tone="offer" /></div>
          <div><span className="row-label">{t.wants}</span>
            <SkillChips skills={profile.wanted} lang={lang} tone="want" /></div>
        </div>
        {profile.offered.some((s) => s.description || s.indicativePrice !== null) && (
          <ul className="offered-details">
            {profile.offered.filter((s) => s.description || s.indicativePrice !== null).map((s) => (
              <li key={s.id}><b>{lang === 'ar' ? s.nameAr : s.nameEn}</b>
                {s.description && <> — {s.description}</>}
                {s.indicativePrice !== null && (
                  <span className="price-tag">{t.fromPrice} {money(s.indicativePrice, s.priceCurrency, lang, t)}</span>
                )}</li>
            ))}
          </ul>
        )}
      </div>
    ),
    portfolio: profile.portfolio.length > 0 ? (
      <div key="portfolio" className="profile-section">
        <h3>{t.portfolio}</h3>
        <div className="portfolio-grid">
          {profile.portfolio.map((p) => (
            <figure key={p.id} className="work">
              {p.imageUrl && <img src={p.imageUrl} alt={p.title} loading="lazy" />}
              <figcaption>
                <div>
                  <b>{p.title}</b>
                  {p.isPinned && <span className="pin-badge">{t.pinned}</span>}
                  <p className="muted small">{p.description}</p>
                  {p.relatedSkillNames.length > 0 && (
                    <div className="chips">
                      {p.relatedSkillNames.map((n) => <span key={n} className="chip chip-offer">{n}</span>)}
                    </div>
                  )}
                  {p.linkUrl && (
                    <a className="work-link" href={p.linkUrl} target="_blank" rel="noreferrer">{t.viewWork}</a>
                  )}
                </div>
              </figcaption>
            </figure>
          ))}
        </div>
      </div>
    ) : null,
    experience: (profile.experiences?.length ?? 0) > 0 ? (
      <div key="experience" className="profile-section">
        <h3>{t.experience}</h3>
        <div className="experience-list">
          {profile.experiences.map((e) => (
            <div key={e.id} className="experience-row">
              <div className="experience-head">
                <b>{e.title}</b>
                <span className="muted small" dir="ltr">
                  {e.startYearMonth} – {e.isCurrent ? t.present : e.endYearMonth}
                </span>
              </div>
              <p className="muted small">{e.organization}{e.location ? ` · ${e.location}` : ''}</p>
              {e.description && <p>{e.description}</p>}
            </div>
          ))}
        </div>
      </div>
    ) : null,
    ratings: profile.ratings.length > 0 ? (
      <div key="ratings" className="profile-section">
        <h3>{t.ratings}</h3>
        <div className="list">
          {profile.ratings.map((r) => (
            <div key={r.id} className="rating-row">
              <Stars value={r.stars} /> <b>{r.raterName}</b>
              <p>{r.comment}</p>
            </div>
          ))}
        </div>
      </div>
    ) : null,
  };

  return (
    <div className="profile-custom" style={{ ['--profile-accent' as string]: accent }}>
      {cover && <img className="profile-cover" src={cover} alt="" loading="lazy" />}
      <div className="person-head big">
        <Avatar user={u} size={84} />
        <div>
          <h2>{u.displayName}</h2>
          {title && <p className="professional-title">{title}</p>}
          <p className="muted">{u.city} · @{u.username}</p>
          <Stars value={u.averageRating} />
          <span className="muted small"> ({u.ratingsCount} {t.ratings} · {u.completedCount} {t.completed})</span>
          {(u.email || u.phone) && (
            <p className="muted small contact-line" dir="auto">
              {[u.email, u.phone].filter(Boolean).join(' · ')}
            </p>
          )}
        </div>
      </div>
      {u.hasUploadedCv && (
        <div className="actions-row">
          <button className="ghost-btn" onClick={() => api.downloadUploadedCv(u.id).catch(fail)}>
            {t.downloadCv} (PDF)
          </button>
        </div>
      )}
      {order.filter((k) => !hidden.includes(k)).map((k) => sections[k])}
    </div>
  );
}

function PublicProfile({ lang, t, skills, userId, me, fail, notify, openRequest }: {
  lang: Lang; t: T; skills: SkillDto[]; userId: string; me: UserDto;
  fail: (e: unknown) => void; notify: (m: string) => void;
  openRequest: (id: string) => void;
}) {
  const [profile, setProfile] = useState<PublicProfileDto | null>(null);
  const [requesting, setRequesting] = useState(false);
  const [reporting, setReporting] = useState(false);
  const [reason, setReason] = useState('');
  const load = useCallback(() => { api.profile(userId).then(setProfile).catch(fail); }, [userId, fail]);
  useEffect(() => { load(); }, [load]);
  if (!profile) return <p className="muted">{t.loading}</p>;
  const u = profile.user;
  const isMe = u.id === me.id;
  return (
    <section className="card profile-page">
      <ProfileSections profile={profile} lang={lang} t={t} fail={fail} />
      {!isMe && (
        <div className="actions-row">
          <button className="primary-btn" onClick={() => setRequesting(true)}>{t.requestService}</button>
          <button className="ghost-btn" onClick={() => setReporting(true)}>{t.report}</button>
          {profile.isBlockedByMe ? (
            <button className="ghost-btn" onClick={async () => {
              try { await api.unblock(u.id); notify(t.success); load(); } catch (e) { fail(e); }
            }}>{t.unblock}</button>
          ) : (
            <button className="danger-btn" onClick={async () => {
              try { await api.block(u.id); notify(t.success); load(); } catch (e) { fail(e); }
            }}>{t.block}</button>
          )}
        </div>
      )}
      {requesting && (
        <NewRequestModal lang={lang} t={t} skills={skills} fail={fail}
          target={{ id: u.id, name: u.displayName }}
          onClose={() => setRequesting(false)}
          onCreated={(id) => { setRequesting(false); notify(t.success); openRequest(id); }} />
      )}
      {reporting && (
        <Modal title={`${t.report}: ${u.displayName}`} onClose={() => setReporting(false)}>
          <div className="form">
            <Field label={t.reason}>
              <textarea rows={3} value={reason} onChange={(e) => setReason(e.target.value)} />
            </Field>
            <button className="primary-btn" onClick={async () => {
              try {
                await api.report({ reportedUserId: u.id, relatedRequestId: null, reason });
                setReporting(false); notify(t.success);
              } catch (e) { fail(e); }
            }}>{t.sendReport}</button>
          </div>
        </Modal>
      )}
    </section>
  );
}

function MyProfile({ lang, t, skills, me, fail, notify, onUserChange }: {
  lang: Lang; t: T; skills: SkillDto[]; me: UserDto;
  fail: (e: unknown) => void; notify: (m: string) => void;
  onUserChange: (u: UserDto) => void;
}) {
  const [profile, setProfile] = useState<PublicProfileDto | null>(null);
  const [form, setForm] = useState({ displayName: me.displayName, city: me.city, bio: me.bio, avatarColor: me.avatarColor });
  const [skillForm, setSkillForm] = useState({ skillId: '', direction: 'Offered', level: 'Intermediate', description: '', indicativePrice: '', priceCurrency: 'Syp' });
  const [workForm, setWorkForm] = useState<{ id: string; title: string; description: string; imageUrl: string; linkUrl: string; relatedSkillIds: string[]; isPinned: boolean }>(
    { id: '', title: '', description: '', imageUrl: '', linkUrl: '', relatedSkillIds: [], isPinned: false });
  const [expForm, setExpForm] = useState({ id: '', title: '', organization: '', location: '', startYearMonth: '', endYearMonth: '', isCurrent: false, description: '' });
  const [layout, setLayout] = useState<{ order: string[]; hidden: string[]; accent: string; cover: string; title: string; phone: string; showEmail: boolean; showPhone: boolean } | null>(null);
  const load = useCallback(() => {
    api.profile(me.id).then((p) => {
      setProfile(p);
      setLayout((prev) => prev ?? {
        order: p.layout?.sectionOrder ?? SECTION_KEYS,
        hidden: p.layout?.hiddenSections ?? [],
        accent: p.layout?.accentColor ?? p.user.accentColor,
        cover: p.layout?.coverImageUrl ?? p.user.coverImageUrl,
        title: p.user.professionalTitle, phone: p.user.phone,
        showEmail: p.user.showEmail, showPhone: p.user.showPhone,
      });
    }).catch(fail);
  }, [me.id, fail]);
  useEffect(() => { load(); }, [load]);

  const moveSection = (key: string, dir: -1 | 1) => {
    if (!layout) return;
    const order = [...layout.order];
    const i = order.indexOf(key);
    const j = i + dir;
    if (j < 0 || j >= order.length) return;
    [order[i], order[j]] = [order[j], order[i]];
    setLayout({ ...layout, order });
  };
  const moveItem = async (kind: 'portfolio' | 'experience', ids: string[], index: number, dir: -1 | 1) => {
    const next = [...ids];
    const j = index + dir;
    if (j < 0 || j >= next.length) return;
    [next[index], next[j]] = [next[j], next[index]];
    try {
      if (kind === 'portfolio') await api.reorderPortfolio(next);
      else await api.reorderExperiences(next);
      load();
    } catch (e) { fail(e); }
  };
  const publicLink = `${window.location.origin}/p/${me.publicSlug || me.username}`;

  return (
    <section className="profile-editor">
      <div className="two-col">
        <div className="card">
          <h2 className="page-title">{t.editProfile}</h2>
          <div className="form">
            <Field label={t.displayName}>
              <input value={form.displayName} onChange={(e) => setForm({ ...form, displayName: e.target.value })} />
            </Field>
            <Field label={t.city}>
              <input value={form.city} onChange={(e) => setForm({ ...form, city: e.target.value })} />
            </Field>
            <Field label={t.bio}>
              <textarea rows={3} value={form.bio} onChange={(e) => setForm({ ...form, bio: e.target.value })} />
            </Field>
            <Field label={t.avatarColor}>
              <input type="color" value={form.avatarColor}
                onChange={(e) => setForm({ ...form, avatarColor: e.target.value })} />
            </Field>
            <button className="primary-btn" onClick={async () => {
              try { onUserChange(await api.updateProfile(form)); notify(t.success); load(); }
              catch (e) { fail(e); }
            }}>{t.save}</button>
          </div>

          <h3>{t.addSkill}</h3>
          <div className="form">
            <Field label={t.skill}>
              <select value={skillForm.skillId}
                onChange={(e) => setSkillForm({ ...skillForm, skillId: e.target.value })}>
                <option value="">—</option>
                {skills.map((s) => (
                  <option key={s.id} value={s.id}>{lang === 'ar' ? s.nameAr : s.nameEn}</option>
                ))}
              </select>
            </Field>
            <div className="inline-fields">
              <Field label={t.direction}>
                <select value={skillForm.direction}
                  onChange={(e) => setSkillForm({ ...skillForm, direction: e.target.value })}>
                  <option value="Offered">{t.offered}</option>
                  <option value="Wanted">{t.wanted}</option>
                </select>
              </Field>
              <Field label={t.level}>
                <select value={skillForm.level}
                  onChange={(e) => setSkillForm({ ...skillForm, level: e.target.value })}>
                  <option value="Beginner">{t.beginner}</option>
                  <option value="Intermediate">{t.intermediate}</option>
                  <option value="Advanced">{t.advanced}</option>
                  <option value="Expert">{t.expert}</option>
                </select>
              </Field>
            </div>
            <Field label={t.description}>
              <input value={skillForm.description}
                onChange={(e) => setSkillForm({ ...skillForm, description: e.target.value })} />
            </Field>
            {skillForm.direction === 'Offered' && (
              <div className="inline-fields">
                <Field label={t.indicativePrice}>
                  <input type="number" min="0" inputMode="numeric" value={skillForm.indicativePrice}
                    placeholder={t.priceOptionalHint}
                    onChange={(e) => setSkillForm({ ...skillForm, indicativePrice: e.target.value })} />
                </Field>
                <Field label={t.currency}>
                  <select value={skillForm.priceCurrency}
                    onChange={(e) => setSkillForm({ ...skillForm, priceCurrency: e.target.value })}>
                    <option value="Syp">{t.syp}</option>
                    <option value="Usd">{t.usd}</option>
                  </select>
                </Field>
              </div>
            )}
            <button className="primary-btn" onClick={async () => {
              try {
                await api.upsertSkill({
                  skillId: skillForm.skillId || skills[0]?.id, direction: skillForm.direction,
                  level: skillForm.level, description: skillForm.description,
                  indicativePrice: skillForm.direction === 'Offered' && skillForm.indicativePrice
                    ? Number(skillForm.indicativePrice) : null,
                  priceCurrency: skillForm.direction === 'Offered' && skillForm.indicativePrice
                    ? skillForm.priceCurrency : null,
                });
                notify(t.success); load();
              } catch (e) { fail(e); }
            }}>{t.add}</button>
          </div>

          <h3>{workForm.id ? t.edit : t.addWork}</h3>
          <div className="form">
            <Field label={t.workTitle}>
              <input value={workForm.title} onChange={(e) => setWorkForm({ ...workForm, title: e.target.value })} />
            </Field>
            <Field label={t.description}>
              <input value={workForm.description} onChange={(e) => setWorkForm({ ...workForm, description: e.target.value })} />
            </Field>
            <Field label={t.imageUrl}>
              <input value={workForm.imageUrl} dir="ltr" onChange={(e) => setWorkForm({ ...workForm, imageUrl: e.target.value })} />
            </Field>
            <Field label={t.linkUrl}>
              <input value={workForm.linkUrl} dir="ltr" onChange={(e) => setWorkForm({ ...workForm, linkUrl: e.target.value })} />
            </Field>
            <Field label={t.relatedSkills}>
              <div className="check-chips">
                {skills.map((s) => {
                  const on = workForm.relatedSkillIds.includes(s.id);
                  return (
                    <button key={s.id} type="button" className={`chip chip-toggle${on ? ' on' : ''}`}
                      onClick={() => setWorkForm({
                        ...workForm,
                        relatedSkillIds: on
                          ? workForm.relatedSkillIds.filter((id) => id !== s.id)
                          : [...workForm.relatedSkillIds, s.id].slice(0, 5),
                      })}>
                      {lang === 'ar' ? s.nameAr : s.nameEn}
                    </button>
                  );
                })}
              </div>
            </Field>
            <label className="check-row">
              <input type="checkbox" checked={workForm.isPinned}
                onChange={(e) => setWorkForm({ ...workForm, isPinned: e.target.checked })} />
              {t.pinWork} — {t.maxPinnedHint}
            </label>
            <div className="actions-row">
              <button className="primary-btn" onClick={async () => {
                try {
                  const body = {
                    title: workForm.title, description: workForm.description,
                    imageUrl: workForm.imageUrl, linkUrl: workForm.linkUrl,
                    relatedSkillIds: workForm.relatedSkillIds, isPinned: workForm.isPinned,
                  };
                  if (workForm.id) await api.updatePortfolio(workForm.id, body);
                  else await api.addPortfolio(body);
                  setWorkForm({ id: '', title: '', description: '', imageUrl: '', linkUrl: '', relatedSkillIds: [], isPinned: false });
                  notify(t.success); load();
                } catch (e) { fail(e); }
              }}>{workForm.id ? t.save : t.add}</button>
              {workForm.id && (
                <button className="ghost-btn" onClick={() =>
                  setWorkForm({ id: '', title: '', description: '', imageUrl: '', linkUrl: '', relatedSkillIds: [], isPinned: false })}>
                  {t.cancel}
                </button>
              )}
            </div>
          </div>

          <h3>{expForm.id ? t.edit : t.addExperience}</h3>
          <div className="form">
            <div className="inline-fields">
              <Field label={t.jobTitle}>
                <input value={expForm.title} onChange={(e) => setExpForm({ ...expForm, title: e.target.value })} />
              </Field>
              <Field label={t.organization}>
                <input value={expForm.organization} onChange={(e) => setExpForm({ ...expForm, organization: e.target.value })} />
              </Field>
            </div>
            <Field label={t.location}>
              <input value={expForm.location} onChange={(e) => setExpForm({ ...expForm, location: e.target.value })} />
            </Field>
            <div className="inline-fields">
              <Field label={t.startMonth}>
                <input value={expForm.startYearMonth} dir="ltr" placeholder="2021-01"
                  onChange={(e) => setExpForm({ ...expForm, startYearMonth: e.target.value })} />
              </Field>
              <Field label={t.endMonth}>
                <input value={expForm.endYearMonth} dir="ltr" placeholder="2024-06" disabled={expForm.isCurrent}
                  onChange={(e) => setExpForm({ ...expForm, endYearMonth: e.target.value })} />
              </Field>
            </div>
            <label className="check-row">
              <input type="checkbox" checked={expForm.isCurrent}
                onChange={(e) => setExpForm({ ...expForm, isCurrent: e.target.checked })} />
              {t.currentJob}
            </label>
            <Field label={t.description}>
              <textarea rows={2} value={expForm.description}
                onChange={(e) => setExpForm({ ...expForm, description: e.target.value })} />
            </Field>
            <div className="actions-row">
              <button className="primary-btn" onClick={async () => {
                try {
                  const body = {
                    title: expForm.title, organization: expForm.organization, location: expForm.location,
                    startYearMonth: expForm.startYearMonth, endYearMonth: expForm.endYearMonth,
                    isCurrent: expForm.isCurrent, description: expForm.description,
                  };
                  if (expForm.id) await api.updateExperience(expForm.id, body);
                  else await api.addExperience(body);
                  setExpForm({ id: '', title: '', organization: '', location: '', startYearMonth: '', endYearMonth: '', isCurrent: false, description: '' });
                  notify(t.success); load();
                } catch (e) { fail(e); }
              }}>{expForm.id ? t.save : t.add}</button>
              {expForm.id && (
                <button className="ghost-btn" onClick={() =>
                  setExpForm({ id: '', title: '', organization: '', location: '', startYearMonth: '', endYearMonth: '', isCurrent: false, description: '' })}>
                  {t.cancel}
                </button>
              )}
            </div>
          </div>
        </div>

        <div className="card">
          <h2 className="page-title">{t.mySkills}</h2>
          {!profile ? <p className="muted">{t.loading}</p> : (
            <>
              {[...profile.offered, ...profile.wanted].map((s) => (
                <div key={s.id} className="manage-row">
                  <span className={`chip chip-${s.direction === 'Offered' ? 'offer' : 'want'}`}>
                    {s.direction === 'Offered' ? t.offers : t.wants}: {lang === 'ar' ? s.nameAr : s.nameEn}
                    {s.indicativePrice !== null && <> · {money(s.indicativePrice, s.priceCurrency, lang, t)}</>}
                  </span>
                  <button className="ghost-btn small" onClick={async () => {
                    try { await api.removeSkill(s.id); load(); } catch (e) { fail(e); }
                  }} aria-label={t.remove}>×</button>
                </div>
              ))}
              <h3>{t.portfolio}</h3>
              {profile.portfolio.map((p, i) => (
                <div key={p.id} className="manage-row work-manage">
                  <span>
                    <b>{p.title}</b>
                    {p.isPinned && <span className="pin-badge">{t.pinned}</span>}
                    {p.relatedSkillNames.length > 0 && (
                      <span className="muted small"> · {p.relatedSkillNames.join('، ')}</span>
                    )}
                  </span>
                  <span className="row-tools">
                    <button className="ghost-btn small" aria-label={t.moveUp}
                      onClick={() => moveItem('portfolio', profile.portfolio.map((x) => x.id), i, -1)}>↑</button>
                    <button className="ghost-btn small" aria-label={t.moveDown}
                      onClick={() => moveItem('portfolio', profile.portfolio.map((x) => x.id), i, 1)}>↓</button>
                    <button className="ghost-btn small" onClick={async () => {
                      try { await api.pinPortfolio(p.id, !p.isPinned); load(); } catch (e) { fail(e); }
                    }}>{p.isPinned ? t.unpinWork : t.pinWork}</button>
                    <button className="ghost-btn small" onClick={() => setWorkForm({
                      id: p.id, title: p.title, description: p.description, imageUrl: p.imageUrl,
                      linkUrl: p.linkUrl, relatedSkillIds: p.relatedSkillIds, isPinned: p.isPinned,
                    })}>{t.edit}</button>
                    <button className="ghost-btn small" onClick={async () => {
                      try { await api.removePortfolio(p.id); load(); } catch (e) { fail(e); }
                    }} aria-label={t.remove}>×</button>
                  </span>
                </div>
              ))}
              <h3>{t.experience}</h3>
              {(profile.experiences ?? []).map((e, i) => (
                <div key={e.id} className="manage-row work-manage">
                  <span><b>{e.title}</b> <span className="muted small">— {e.organization}</span></span>
                  <span className="row-tools">
                    <button className="ghost-btn small" aria-label={t.moveUp}
                      onClick={() => moveItem('experience', profile.experiences.map((x) => x.id), i, -1)}>↑</button>
                    <button className="ghost-btn small" aria-label={t.moveDown}
                      onClick={() => moveItem('experience', profile.experiences.map((x) => x.id), i, 1)}>↓</button>
                    <button className="ghost-btn small" onClick={() => setExpForm({
                      id: e.id, title: e.title, organization: e.organization, location: e.location,
                      startYearMonth: e.startYearMonth, endYearMonth: e.endYearMonth,
                      isCurrent: e.isCurrent, description: e.description,
                    })}>{t.edit}</button>
                    <button className="ghost-btn small" onClick={async () => {
                      try { await api.removeExperience(e.id); load(); } catch (err) { fail(err); }
                    }} aria-label={t.remove}>×</button>
                  </span>
                </div>
              ))}
            </>
          )}
        </div>
      </div>

      {layout && profile && (
        <div className="two-col customize-grid">
          <div className="card">
            <h2 className="page-title">{t.customizeProfile}</h2>
            <div className="form">
              <Field label={t.professionalTitle}>
                <input value={layout.title} placeholder={t.professionalTitleHint}
                  onChange={(e) => setLayout({ ...layout, title: e.target.value })} />
              </Field>
              <Field label={t.coverImageUrl}>
                <input value={layout.cover} dir="ltr"
                  onChange={(e) => setLayout({ ...layout, cover: e.target.value })} />
              </Field>
              <Field label={t.accentColor}>
                <div className="palette">
                  {PALETTE.map((c) => (
                    <button key={c} type="button" aria-label={c}
                      className={`swatch${layout.accent === c ? ' on' : ''}`}
                      style={{ background: c }}
                      onClick={() => setLayout({ ...layout, accent: c })} />
                  ))}
                </div>
              </Field>
              <Field label={t.sectionOrder}>
                <div className="section-order">
                  {layout.order.map((key, i) => (
                    <div key={key} className="manage-row">
                      <label className="check-row">
                        <input type="checkbox" checked={!layout.hidden.includes(key)}
                          onChange={(e) => setLayout({
                            ...layout,
                            hidden: e.target.checked
                              ? layout.hidden.filter((k) => k !== key)
                              : [...layout.hidden, key],
                          })} />
                        {sectionLabel(key, t)}
                      </label>
                      <span className="row-tools">
                        <button className="ghost-btn small" aria-label={t.moveUp}
                          disabled={i === 0} onClick={() => moveSection(key, -1)}>↑</button>
                        <button className="ghost-btn small" aria-label={t.moveDown}
                          disabled={i === layout.order.length - 1}
                          onClick={() => moveSection(key, 1)}>↓</button>
                      </span>
                    </div>
                  ))}
                </div>
              </Field>
              <Field label={t.phone}>
                <input value={layout.phone} dir="ltr" inputMode="tel"
                  onChange={(e) => setLayout({ ...layout, phone: e.target.value })} />
              </Field>
              <label className="check-row">
                <input type="checkbox" checked={layout.showEmail}
                  onChange={(e) => setLayout({ ...layout, showEmail: e.target.checked })} />
                {t.showEmail}
              </label>
              <label className="check-row">
                <input type="checkbox" checked={layout.showPhone}
                  onChange={(e) => setLayout({ ...layout, showPhone: e.target.checked })} />
                {t.showPhone}
              </label>
              <p className="muted small">{t.contactPrivateHint}</p>
              <Field label={t.publicLink}>
                <div className="inline-fields">
                  <input value={publicLink} readOnly dir="ltr" />
                  <button className="ghost-btn" type="button" onClick={async () => {
                    try { await navigator.clipboard.writeText(publicLink); notify(t.linkCopied); }
                    catch (e) { fail(e); }
                  }}>{t.copyLink}</button>
                </div>
              </Field>
              <button className="primary-btn" onClick={async () => {
                try {
                  await api.updateLayout({
                    sectionOrder: layout.order, hiddenSections: layout.hidden,
                    accentColor: layout.accent, coverImageUrl: layout.cover,
                    professionalTitle: layout.title, phone: layout.phone,
                    showEmail: layout.showEmail, showPhone: layout.showPhone,
                  });
                  notify(t.success); load();
                } catch (e) { fail(e); }
              }}>{t.save}</button>
            </div>

            <h3>{t.cvTitle}</h3>
            <p className="muted small">{t.cvHint}</p>
            <div className="actions-row">
              <button className="primary-btn" onClick={() => api.generateCv('pdf').catch(fail)}>
                {t.generateCvPdf}
              </button>
              <button className="ghost-btn" onClick={() => api.generateCv('docx').catch(fail)}>
                {t.generateCvDocx}
              </button>
            </div>
            <div className="form cv-upload">
              <Field label={t.uploadCv}>
                <input type="file" accept="application/pdf,.pdf" onChange={async (e) => {
                  const file = e.target.files?.[0];
                  if (!file) return;
                  try { await api.uploadCv(file); notify(t.success); load(); }
                  catch (err) { fail(err); }
                  e.target.value = '';
                }} />
              </Field>
              {profile.user.hasUploadedCv && (
                <>
                  <p className="muted small">{t.uploadedCvReady}</p>
                  <div className="actions-row">
                    <button className="ghost-btn" onClick={() => api.downloadUploadedCv(me.id).catch(fail)}>
                      {t.downloadCv}
                    </button>
                    <button className="danger-btn" onClick={async () => {
                      try { await api.removeCv(); notify(t.success); load(); } catch (e) { fail(e); }
                    }}>{t.removeCv}</button>
                  </div>
                </>
              )}
            </div>
          </div>

          <div className="card preview-card">
            <h2 className="page-title">{t.livePreview}</h2>
            <ProfileSections profile={profile} lang={lang} t={t} fail={fail}
              draft={{
                order: layout.order, hidden: layout.hidden, accent: layout.accent,
                cover: layout.cover, title: layout.title,
              }} />
          </div>
        </div>
      )}
    </section>
  );
}

function RequestDetail({ lang, t, id, me, fail, notify, back, openProfile }: {
  lang: Lang; t: T; id: string; me: UserDto;
  fail: (e: unknown) => void; notify: (m: string) => void;
  back: () => void; openProfile: (id: string) => void;
}) {
  const [detail, setDetail] = useState<RequestDetailDto | null>(null);
  const [messages, setMessages] = useState<MessageDto[]>([]);
  const [offerForm, setOfferForm] = useState({ message: '', exchangeTerms: '', compensationType: 'Exchange', priceAmount: '', priceCurrency: 'Syp', deliveryDays: '7', terms: '' });
  const [draft, setDraft] = useState('');
  const [attachment, setAttachment] = useState<File | null>(null);
  const [stars, setStars] = useState(5);
  const [comment, setComment] = useState('');

  const load = useCallback(async () => {
    try {
      const d = await api.requestDetail(id);
      setDetail(d);
      if (d.canMessage) setMessages(await api.messages(id));
    } catch (e) { fail(e); }
  }, [id, fail]);
  useEffect(() => { load(); }, [load]);
  // Live message/notification push reloads the thread without manual refresh.
  useEffect(() => {
    const onPush = () => { load(); };
    window.addEventListener('skillsync:notification', onPush);
    return () => window.removeEventListener('skillsync:notification', onPush);
  }, [load]);

  if (!detail) return <p className="muted">{t.loading}</p>;
  const r = detail.request;
  const isRequester = r.requesterId === me.id;
  const isProvider = r.providerId === me.id;
  const myPendingOffer = detail.offers.find((o) => o.providerId === me.id && o.status === 'Pending');

  const act = async (fn: () => Promise<unknown>) => {
    try { await fn(); notify(t.success); await load(); } catch (e) { fail(e); }
  };

  return (
    <section className="card request-page">
      <button className="ghost-btn" onClick={back}>{t.back}</button>
      <div className="request-head">
        <h2>{r.title}</h2>
        <StatusBadge status={r.status} t={t} />
      </div>
      <p className="muted small">
        {lang === 'ar' ? r.skillNameAr : r.skillNameEn} · {r.city} · {t.requester}:{' '}
        <button className="link-btn" onClick={() => openProfile(r.requesterId)}>{r.requesterName}</button>
        {r.providerName && r.providerId && (
          <> · {t.provider}: <button className="link-btn"
            onClick={() => openProfile(r.providerId!)}>{r.providerName}</button></>
        )}
      </p>
      <p>{r.description}</p>
      <CompensationLine r={r} lang={lang} t={t} />
      {(r.agreedAmount !== null || r.agreedExchangeTerms) && (
        <div className="agreed-box">
          <b>{r.agreedAmount !== null ? t.agreedAmount : t.agreedTerms}:</b>{' '}
          {r.agreedAmount !== null
            ? money(r.agreedAmount, r.agreedCurrency, lang, t)
            : r.agreedExchangeTerms}
          {r.agreedAmount !== null && <p className="paid-note">{t.paidOutside}</p>}
          {(r.requesterConfirmed || r.providerConfirmed) && (
            <p className="muted small">
              {r.requesterConfirmed && r.providerConfirmed ? t.bothConfirmed
                : (isRequester ? r.requesterConfirmed : r.providerConfirmed)
                  ? t.confirmedByMe : t.waitingOtherConfirm}
            </p>
          )}
        </div>
      )}

      <div className="actions-row">
        {(isRequester || isProvider) && r.status === 'InProgress' && (
          <button className="primary-btn"
            disabled={isRequester ? r.requesterConfirmed : r.providerConfirmed}
            onClick={() => act(() => api.completeRequest(id))}>
            {(isRequester ? r.requesterConfirmed : r.providerConfirmed)
              ? t.confirmedByMe : t.confirmReceipt}
          </button>
        )}
        {(isRequester || (isProvider && r.status === 'Open')) && r.status !== 'Completed'
          && r.status !== 'Cancelled' && (
          <button className="danger-btn" onClick={() => act(() => api.cancelRequest(id, ''))}>
            {t.cancelRequest}
          </button>
        )}
      </div>

      {r.status === 'Open' && !r.isBiddingOpen && !isRequester && (
        <p className="paid-note">{t.biddingClosed}</p>
      )}
      {r.status === 'Open' && r.isBiddingOpen && !isRequester && !myPendingOffer && (
        <div className="offer-box">
          <h3>{t.sendOffer}</h3>
          <div className="form">
            <Field label={t.offerMessage}>
              <textarea rows={2} value={offerForm.message}
                onChange={(e) => setOfferForm({ ...offerForm, message: e.target.value })} />
            </Field>
            {r.compensationType === 'Either' && (
              <Field label={t.compensationType}>
                <select value={offerForm.compensationType}
                  onChange={(e) => setOfferForm({ ...offerForm, compensationType: e.target.value })}>
                  <option value="Exchange">{t.compExchange}</option>
                  <option value="Money">{t.compMoney}</option>
                </select>
              </Field>
            )}
            {(r.compensationType === 'Money'
              || (r.compensationType === 'Either' && offerForm.compensationType === 'Money')) ? (
              <>
                <div className="inline-fields">
                  <Field label={t.yourPrice}>
                    <input type="number" min="0" inputMode="numeric" value={offerForm.priceAmount}
                      onChange={(e) => setOfferForm({ ...offerForm, priceAmount: e.target.value })} />
                  </Field>
                  <Field label={t.currency}>
                    <select value={offerForm.priceCurrency}
                      onChange={(e) => setOfferForm({ ...offerForm, priceCurrency: e.target.value })}>
                      <option value="Syp">{t.syp}</option>
                      <option value="Usd">{t.usd}</option>
                    </select>
                  </Field>
                </div>
                <p className="paid-note">{t.paidOutside}</p>
              </>
            ) : (
              <Field label={t.exchangeTerms}>
                <input value={offerForm.exchangeTerms}
                  onChange={(e) => setOfferForm({ ...offerForm, exchangeTerms: e.target.value })} />
              </Field>
            )}
            <div className="inline-fields">
              <Field label={t.deliveryDays}>
                <input type="number" min="1" max="365" inputMode="numeric" value={offerForm.deliveryDays}
                  onChange={(e) => setOfferForm({ ...offerForm, deliveryDays: e.target.value })} />
              </Field>
              <Field label={t.offerTerms}>
                <input value={offerForm.terms}
                  onChange={(e) => setOfferForm({ ...offerForm, terms: e.target.value })} />
              </Field>
            </div>
            <p className="paid-note">{t.sealedOffersNote}</p>
            <button className="primary-btn" onClick={() => act(async () => {
              const comp = r.compensationType === 'Money' ? 'Money'
                : r.compensationType === 'Exchange' ? 'Exchange' : offerForm.compensationType;
              await api.createOffer(id, {
                message: offerForm.message, exchangeTerms: offerForm.exchangeTerms,
                compensationType: comp,
                priceAmount: comp === 'Money' && offerForm.priceAmount ? Number(offerForm.priceAmount) : null,
                priceCurrency: comp === 'Money' ? offerForm.priceCurrency : null,
                deliveryDays: Number(offerForm.deliveryDays) || 7, terms: offerForm.terms,
              });
              setOfferForm({ message: '', exchangeTerms: '', compensationType: 'Exchange', priceAmount: '', priceCurrency: 'Syp', deliveryDays: '7', terms: '' });
            })}>{t.sendOffer}</button>
          </div>
        </div>
      )}

      {detail.offers.length > 0 && (
        <>
          <h3>{t.offersCount} ({detail.offers.length})</h3>
          {isRequester && <p className="muted small">{t.awardCriteria}</p>}
          <div className="list">
            {detail.offers.map((o) => (
              <div key={o.id} className="offer-row">
                <div>
                  <button className="link-btn" onClick={() => openProfile(o.providerId)}>
                    <b>{o.providerName}</b>
                  </button>
                  <span className="muted small"> · {o.providerCity} · </span>
                  <Stars value={o.providerRating} />
                  <StatusBadge status={o.status} t={t} />
                  <p>{o.message}</p>
                  {o.priceAmount !== null
                    ? <p className="exchange money-line"><b>{t.yourPrice}:</b> {money(o.priceAmount, o.priceCurrency, lang, t)}</p>
                    : o.exchangeTerms && <p className="exchange"><b>{t.inExchange}:</b> {o.exchangeTerms}</p>}
                  <p className="muted small">{t.deliveryIn} {o.deliveryDays} {t.days}
                    {o.providerRatingsCount > 0 && <> · {o.providerRatingsCount} {t.ratings}</>}</p>
                  {o.terms && <p className="exchange">{o.terms}</p>}
                </div>
                <div className="actions-row">
                  {isRequester && o.status === 'Pending' && r.status === 'Open' && (
                    <>
                      <button className="primary-btn small"
                        onClick={() => act(() => api.acceptOffer(id, o.id))}>{t.accept}</button>
                      <button className="ghost-btn small"
                        onClick={() => act(() => api.rejectOffer(id, o.id))}>{t.reject}</button>
                    </>
                  )}
                  {o.providerId === me.id && o.status === 'Pending' && (
                    <button className="ghost-btn small"
                      onClick={() => act(() => api.withdrawOffer(o.id))}>{t.withdraw}</button>
                  )}
                </div>
              </div>
            ))}
          </div>
        </>
      )}

      {detail.canMessage && (
        <div className="messages-box">
          <h3>{t.messages}</h3>
          <div className="thread">
            {messages.map((m) => (
              <div key={m.id} className={m.isMine ? 'bubble mine' : 'bubble'}>
                <small>{m.senderName} · {new Date(m.createdAtUtc).toLocaleString(lang === 'ar' ? 'ar' : 'en')}</small>
                {m.body && <p>{m.body}</p>}
                {m.attachmentFileName && <AttachmentView message={m} t={t} fail={fail} />}
              </div>
            ))}
          </div>
          <div className="composer">
            <input value={draft} placeholder={t.messagePlaceholder}
              onChange={(e) => setDraft(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter' && draft.trim()) {
                  act(async () => { await api.sendMessage(id, draft); setDraft(''); });
                }
              }} />
            <label className="ghost-btn attach-btn">
              {attachment ? attachment.name : t.attachFile}
              <input type="file" hidden accept="image/png,image/jpeg,image/webp,application/pdf"
                onChange={(e) => setAttachment(e.target.files?.[0] ?? null)} />
            </label>
            <button className="primary-btn" disabled={!draft.trim() && !attachment}
              onClick={() => act(async () => {
                if (attachment) await api.sendMessageWithAttachment(id, draft, attachment);
                else await api.sendMessage(id, draft);
                setDraft(''); setAttachment(null);
              })}>
              {t.send}
            </button>
          </div>
        </div>
      )}

      {detail.canRate && (
        <div className="rate-box">
          <h3>{t.rate}</h3>
          <div className="star-picker">
            {[1, 2, 3, 4, 5].map((s) => (
              <button key={s} className={s <= stars ? 'star on' : 'star'}
                onClick={() => setStars(s)}>★</button>
            ))}
          </div>
          <Field label={t.comment}>
            <textarea rows={2} value={comment} onChange={(e) => setComment(e.target.value)} />
          </Field>
          <button className="primary-btn"
            onClick={() => act(() => api.rate(id, stars, comment))}>{t.submitRating}</button>
        </div>
      )}
    </section>
  );
}

function AttachmentView({ message, t, fail }: {
  message: MessageDto; t: T; fail: (e: unknown) => void;
}) {
  const [url, setUrl] = useState<string | null>(null);
  const isImage = message.attachmentContentType?.startsWith('image/');
  useEffect(() => {
    if (!isImage) return;
    let objectUrl: string | null = null;
    api.attachmentUrl(message.id).then((u) => { objectUrl = u; setUrl(u); })
      .catch(() => undefined);
    return () => { if (objectUrl) URL.revokeObjectURL(objectUrl); };
  }, [message.id, isImage]);
  return (
    <div className="attachment">
      {isImage && url && <img src={url} alt={message.attachmentFileName ?? t.attachment} />}
      <button className="link-btn" onClick={async () => {
        try {
          const u = url ?? await api.attachmentUrl(message.id);
          const a = document.createElement('a');
          a.href = u; a.download = message.attachmentFileName ?? 'attachment'; a.click();
        } catch (e) { fail(e); }
      }}>{t.downloadAttachment}: {message.attachmentFileName}</button>
    </div>
  );
}

function Notifications({ t, fail, openRequest }: {
  t: T; fail: (e: unknown) => void; openRequest: (id: string) => void;
}) {
  const [list, setList] = useState<NotificationDto[] | null>(null);
  const load = useCallback(() => { api.notifications().then(setList).catch(fail); }, [fail]);
  useEffect(() => { load(); }, [load]);
  return (
    <section>
      <div className="page-head">
        <h2 className="page-title">{t.notifications}</h2>
        <button className="ghost-btn" onClick={async () => {
          try { await api.markNotificationsRead(); load(); } catch (e) { fail(e); }
        }}>{t.markAllRead}</button>
      </div>
      {list === null ? <SkeletonGrid />
        : list.length === 0 ? <Empty t={t} />
        : <div className="list">{list.map((n) => (
            <div key={n.id} className={n.isRead ? 'card notif read' : 'card notif'}
              onClick={() => n.relatedRequestId && openRequest(n.relatedRequestId)}>
              <b>{n.title}</b>
              <p className="muted">{n.body}</p>
              <small className="muted">{new Date(n.createdAtUtc).toLocaleString()}</small>
            </div>
          ))}</div>}
    </section>
  );
}

function Admin({ lang, t, fail, notify }: {
  lang: Lang; t: T; fail: (e: unknown) => void; notify: (m: string) => void;
}) {
  const [stats, setStats] = useState<AdminStatsDto | null>(null);
  const [reports, setReports] = useState<ReportDto[]>([]);
  const [users, setUsers] = useState<AdminUserDto[]>([]);
  const [logs, setLogs] = useState<SystemLogDto[]>([]);
  const [skillForm, setSkillForm] = useState({ nameAr: '', nameEn: '', category: '' });
  const [insights, setInsights] = useState<AdminInsightsDto | null>(null);
  const [queue, setQueue] = useState<AdminUserDto[]>([]);
  const [flags, setFlags] = useState<AbuseFlagDto[]>([]);
  const load = useCallback(() => {
    api.adminStats().then(setStats).catch(fail);
    api.adminReports().then(setReports).catch(fail);
    api.adminUsers().then(setUsers).catch(fail);
    api.adminLogs().then(setLogs).catch(fail);
    api.adminInsights().then(setInsights).catch(fail);
    api.adminReviewQueue().then(setQueue).catch(fail);
    api.adminAbuseFlags().then(setFlags).catch(fail);
  }, [fail]);
  useEffect(() => { load(); }, [load]);
  const act = async (fn: () => Promise<unknown>) => {
    try { await fn(); notify(t.success); load(); } catch (e) { fail(e); }
  };
  const statCards = useMemo(() => stats ? [
    [t.users, stats.users], [t.skill, stats.skills],
    [`${t.statusOpen}`, stats.openRequests], [`${t.statusInProgress}`, stats.inProgressRequests],
    [`${t.statusCompleted}`, stats.completedRequests], [t.offersCount, stats.offers],
    [t.messages, stats.messages], [t.ratings, stats.ratings],
    [t.reports, stats.openReports], [t.logs, stats.systemLogs],
  ] as [string, number][] : [], [stats, t]);

  return (
    <section>
      <h2 className="page-title">{t.admin}</h2>
      <div className="stats-grid">
        {statCards.map(([label, value]) => (
          <div key={label} className="card stat"><b>{value}</b><span>{label}</span></div>
        ))}
      </div>

      {insights && (
        <>
          <h3>{t.growthActivity}</h3>
          <div className="stats-grid">
            <div className="card stat"><b>{insights.completionRate}%</b><span>{t.completionRate}</span></div>
            <div className="card stat"><b>{insights.averageRating}</b><span>{t.averageRating}</span></div>
            <div className="card stat"><b>{insights.newUsersLast7Days}</b><span>{t.newUsersWeek}</span></div>
            <div className="card stat"><b>{insights.activeUsersLast7Days}</b><span>{t.activeWeek}</span></div>
          </div>
          <div className="card activity-chart" aria-label={t.growthActivity}>
            {insights.last14Days.map((d) => {
              const total = d.newUsers + d.newRequests + d.newOffers + d.newMessages;
              const max = Math.max(1, ...insights.last14Days.map(
                (x) => x.newUsers + x.newRequests + x.newOffers + x.newMessages));
              return (
                <div key={d.date} className="activity-col" title={`${d.date}: ${total}`}>
                  <div className="activity-bar" style={{ height: `${Math.max(4, (total / max) * 100)}%` }} />
                  <small>{d.date.slice(5)}</small>
                </div>
              );
            })}
          </div>
        </>
      )}

      <h3>{t.reviewQueue} ({queue.length})</h3>
      <div className="list">
        {queue.map((u) => (
          <div key={u.id} className="card manage-row">
            <div>
              <b>{u.displayName}</b> <span className="muted">@{u.username} · {u.city}</span>
              <span className="badge">{t.pendingReviewBadge}</span>
              <p className="muted small">{u.requestsCount} {t.myRequests}</p>
            </div>
            <div className="actions-row">
              <button className="primary-btn small"
                onClick={() => act(() => api.adminUserAction(u.id, 'approve'))}>{t.approveAccount}</button>
              <button className="danger-btn small"
                onClick={() => act(() => api.adminUserAction(u.id, 'reject'))}>{t.rejectAccount}</button>
            </div>
          </div>
        ))}
        {queue.length === 0 && <p className="muted">{t.noResults}</p>}
      </div>

      <h3>{t.abuseFlags}</h3>
      <div className="list">
        {flags.map((f) => (
          <div key={f.id} className="card">
            <b>{f.userAName}</b> ⇄ <b>{f.userBName}</b>
            <span className="badge">{f.status}</span>
            <p>{f.detail}</p>
            {f.status === 'Open' && (
              <div className="actions-row">
                <button className="danger-btn small"
                  onClick={() => act(() => api.adminResolveAbuseFlag(f.id, 'Confirmed'))}>{t.confirmFlag}</button>
                <button className="ghost-btn small"
                  onClick={() => act(() => api.adminResolveAbuseFlag(f.id, 'Dismissed'))}>{t.dismissFlag}</button>
              </div>
            )}
          </div>
        ))}
        {flags.length === 0 && <p className="muted">{t.noResults}</p>}
      </div>

      <h3>{t.reports}</h3>
      <div className="list">
        {reports.map((r) => (
          <div key={r.id} className="card">
            <b>{r.reporterName}</b> — {t.report}: <b>{r.reportedName}</b>
            <span className="badge">{r.status}</span>
            <p>{r.reason}</p>
            {r.status === 'Open' && (
              <div className="actions-row">
                <button className="primary-btn small"
                  onClick={() => act(() => api.resolveReport(r.id, 'Reviewed', ''))}>{t.resolve}</button>
                <button className="ghost-btn small"
                  onClick={() => act(() => api.resolveReport(r.id, 'Dismissed', ''))}>{t.dismiss}</button>
              </div>
            )}
          </div>
        ))}
        {reports.length === 0 && <p className="muted">{t.noResults}</p>}
      </div>

      <h3>{t.users}</h3>
      <div className="list">
        {users.map((u) => (
          <div key={u.id} className="card manage-row">
            <div>
              <b>{u.displayName}</b> <span className="muted">@{u.username} · {u.city}</span>
              {u.isAdmin && <span className="badge">admin</span>}
              {u.isSuspended && <span className="badge badge-cancelled">{t.suspend}</span>}
              {u.isHidden && <span className="badge badge-hidden">{t.hide}</span>}
              <p className="muted small">{u.requestsCount} {t.myRequests} · {u.reportsAgainst} {t.reports}</p>
            </div>
            {!u.isAdmin && (
              <div className="actions-row">
                {u.isSuspended
                  ? <button className="ghost-btn small" onClick={() => act(() => api.adminUserAction(u.id, 'unsuspend'))}>{t.unsuspend}</button>
                  : <button className="danger-btn small" onClick={() => act(() => api.adminUserAction(u.id, 'suspend'))}>{t.suspend}</button>}
                {u.isHidden
                  ? <button className="ghost-btn small" onClick={() => act(() => api.adminUserAction(u.id, 'unhide'))}>{t.unhide}</button>
                  : <button className="ghost-btn small" onClick={() => act(() => api.adminUserAction(u.id, 'hide'))}>{t.hide}</button>}
              </div>
            )}
          </div>
        ))}
      </div>

      <h3>{t.newSkill}</h3>
      <div className="card form inline-form">
        <Field label={t.nameAr}>
          <input value={skillForm.nameAr} onChange={(e) => setSkillForm({ ...skillForm, nameAr: e.target.value })} />
        </Field>
        <Field label={t.nameEn}>
          <input value={skillForm.nameEn} dir="ltr" onChange={(e) => setSkillForm({ ...skillForm, nameEn: e.target.value })} />
        </Field>
        <Field label={t.category}>
          <input value={skillForm.category} onChange={(e) => setSkillForm({ ...skillForm, category: e.target.value })} />
        </Field>
        <button className="primary-btn" onClick={() => act(async () => {
          await api.adminCreateSkill(skillForm);
          setSkillForm({ nameAr: '', nameEn: '', category: '' });
        })}>{t.add}</button>
      </div>

      <h3>{t.logs} (SYSTEM_LOGS)</h3>
      <div className="list">
        {logs.map((l) => (
          <div key={l.id} className="card log-row">
            <span className="badge badge-cancelled">{l.level}</span>
            <b>{l.category}</b> <span className="muted small">
              {new Date(l.timestampUtc).toLocaleString(lang === 'ar' ? 'ar' : 'en')}
              {l.requestMethod && ` · ${l.requestMethod} ${l.requestPath} · ${l.statusCode}`}
            </span>
            <p>{l.message}</p>
          </div>
        ))}
        {logs.length === 0 && <p className="muted">{t.noResults}</p>}
      </div>
    </section>
  );
}
