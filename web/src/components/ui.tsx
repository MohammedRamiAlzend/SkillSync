import type { ReactNode } from 'react';
import type { UserDto, UserSkillDto } from '../api/client';
import type { Dict, Lang } from '../i18n/translations';

export function Avatar({ user, size = 52 }: { user: UserDto; size?: number }) {
  const initial = user.displayName.trim().charAt(0) || '?';
  return (
    <div className="avatar" style={{ background: user.avatarColor, width: size, height: size, fontSize: size * 0.42 }}>
      {initial}
    </div>
  );
}

export function Stars({ value }: { value: number }) {
  return (
    <span className="stars" title={value.toFixed(1)}>
      {'★'.repeat(Math.round(value))}<span className="stars-dim">{'★'.repeat(5 - Math.round(value))}</span>
      <b>{value > 0 ? value.toFixed(1) : '—'}</b>
    </span>
  );
}

export function SkillChips({ skills, lang, tone }: { skills: UserSkillDto[]; lang: Lang; tone: 'offer' | 'want' }) {
  if (skills.length === 0) return <span className="muted">—</span>;
  return (
    <div className="chips">
      {skills.map((s) => (
        <span key={s.id} className={`chip chip-${tone}`} title={s.description}>
          {lang === 'ar' ? s.nameAr : s.nameEn}
        </span>
      ))}
    </div>
  );
}

export function StatusBadge({ status, t }: { status: string; t: Dict }) {
  const label = ({
    Open: t.statusOpen, InProgress: t.statusInProgress, Completed: t.statusCompleted,
    Cancelled: t.statusCancelled, Hidden: t.statusHidden, Pending: t.statusPending,
    Accepted: t.statusAccepted, Rejected: t.statusRejected, Withdrawn: t.statusWithdrawn,
  } as Record<string, string>)[status] ?? status;
  return <span className={`badge badge-${status.toLowerCase()}`}>{label}</span>;
}

export function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal" onClick={(e) => e.stopPropagation()}>
        <div className="modal-head">
          <h3>{title}</h3>
          <button className="icon-btn" onClick={onClose} aria-label="close">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round"><path d="M5 5l14 14M19 5L5 19" /></svg>
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="field">
      <span>{label}</span>
      {children}
    </label>
  );
}
