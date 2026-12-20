import { useCallback, useEffect, useMemo, useState } from 'react';
import {
  api, ApiError, getToken, setToken,
  type AdminStatsDto, type AdminUserDto, type DiscoveryCardDto, type MessageDto,
  type NotificationDto, type PublicProfileDto, type ReportDto, type RequestDetailDto,
  type RequestDto, type SkillDto, type SystemLogDto, type UserDto,
} from './api/client';
import { dict, type Lang } from './i18n/translations';
import { Avatar, Field, Modal, SkillChips, Stars, StatusBadge } from './components/ui';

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

  useEffect(() => {
    if (!getToken()) return;
    api.me().then((me) => {
      setUser(me);
      setActions(JSON.parse(localStorage.getItem('skillsync.actions') || '[]'));
    }).catch(() => setToken(null));
  }, []);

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
          <span className="brand-mark" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round"><path d="M4 7h13"/><path d="m13 3 4 4-4 4"/><path d="M20 17H7"/><path d="m11 13-4 4 4 4"/></svg></span>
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
        {!user && <Hero t={t} onStart={() => setAuthOpen(true)} />}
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


function Hero({ t, onStart }: { t: T; onStart: () => void }) {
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
              <span className="ledger-swap" aria-hidden="true">
                <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M4 7h13"/><path d="m13 3 4 4-4 4"/><path d="M20 17H7"/><path d="m11 13-4 4 4 4"/></svg>
              </span>
              <div className="ledger-side-end"><b>{b}</b><small>{bCity}</small></div>
            </div>
          ))}
        </div>
      </div>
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

function AuthModal({ t, onClose, onAuth, fail }: {
  t: T; onClose: () => void;
  onAuth: (token: string, u: UserDto, acts: string[]) => void;
  fail: (e: unknown) => void;
}) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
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
        <input placeholder={t.searchPlaceholder} value={query}
          onChange={(e) => setQuery(e.target.value)} />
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
  const [form, setForm] = useState({ skillId: '', title: '', description: '', exchangeOffer: '', city: '', compensationType: 'Exchange', budgetAmount: '', budgetCurrency: 'Syp' });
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
      <div className="person-head big">
        <Avatar user={u} size={84} />
        <div>
          <h2>{u.displayName}</h2>
          <p className="muted">{u.city} · @{u.username}</p>
          <Stars value={u.averageRating} />
          <span className="muted small"> ({u.ratingsCount} {t.ratings} · {u.completedCount} {t.completed})</span>
          <p className="bio">{u.bio}</p>
        </div>
      </div>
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
      {profile.portfolio.length > 0 && (
        <>
          <h3>{t.portfolio}</h3>
          <div className="portfolio-grid">
            {profile.portfolio.map((p) => (
              <figure key={p.id} className="work">
                {p.imageUrl && <img src={p.imageUrl} alt={p.title} loading="lazy" />}
                <figcaption><b>{p.title}</b><p className="muted small">{p.description}</p></figcaption>
              </figure>
            ))}
          </div>
        </>
      )}
      {profile.ratings.length > 0 && (
        <>
          <h3>{t.ratings}</h3>
          <div className="list">
            {profile.ratings.map((r) => (
              <div key={r.id} className="rating-row">
                <Stars value={r.stars} /> <b>{r.raterName}</b>
                <p>{r.comment}</p>
              </div>
            ))}
          </div>
        </>
      )}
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
  const [workForm, setWorkForm] = useState({ title: '', description: '', imageUrl: '', linkUrl: '' });
  const load = useCallback(() => { api.profile(me.id).then(setProfile).catch(fail); }, [me.id, fail]);
  useEffect(() => { load(); }, [load]);

  return (
    <section className="two-col">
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
            try { onUserChange(await api.updateProfile(form)); notify(t.success); }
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

        <h3>{t.addWork}</h3>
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
          <button className="primary-btn" onClick={async () => {
            try { await api.addPortfolio(workForm); notify(t.success); load(); }
            catch (e) { fail(e); }
          }}>{t.add}</button>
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
            <div className="portfolio-grid">
              {profile.portfolio.map((p) => (
                <figure key={p.id} className="work">
                  {p.imageUrl && <img src={p.imageUrl} alt={p.title} loading="lazy" />}
                  <figcaption>
                    <b>{p.title}</b>
                    <button className="ghost-btn small" onClick={async () => {
                      try { await api.removePortfolio(p.id); load(); } catch (e) { fail(e); }
                    }} aria-label={t.remove}>×</button>
                  </figcaption>
                </figure>
              ))}
            </div>
          </>
        )}
      </div>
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
  const [offerForm, setOfferForm] = useState({ message: '', exchangeTerms: '', compensationType: 'Exchange', priceAmount: '', priceCurrency: 'Syp' });
  const [draft, setDraft] = useState('');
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

      {r.status === 'Open' && !isRequester && !myPendingOffer && (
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
            <button className="primary-btn" onClick={() => act(async () => {
              const comp = r.compensationType === 'Money' ? 'Money'
                : r.compensationType === 'Exchange' ? 'Exchange' : offerForm.compensationType;
              await api.createOffer(id, {
                message: offerForm.message, exchangeTerms: offerForm.exchangeTerms,
                compensationType: comp,
                priceAmount: comp === 'Money' && offerForm.priceAmount ? Number(offerForm.priceAmount) : null,
                priceCurrency: comp === 'Money' ? offerForm.priceCurrency : null,
              });
              setOfferForm({ message: '', exchangeTerms: '', compensationType: 'Exchange', priceAmount: '', priceCurrency: 'Syp' });
            })}>{t.sendOffer}</button>
          </div>
        </div>
      )}

      {detail.offers.length > 0 && (
        <>
          <h3>{t.offersCount} ({detail.offers.length})</h3>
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
                <p>{m.body}</p>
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
            <button className="primary-btn" disabled={!draft.trim()}
              onClick={() => act(async () => { await api.sendMessage(id, draft); setDraft(''); })}>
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
  const load = useCallback(() => {
    api.adminStats().then(setStats).catch(fail);
    api.adminReports().then(setReports).catch(fail);
    api.adminUsers().then(setUsers).catch(fail);
    api.adminLogs().then(setLogs).catch(fail);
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
