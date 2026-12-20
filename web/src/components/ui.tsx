import type { ReactNode } from 'react';
import type { UserDto, UserSkillDto } from '../api/client';
import type { Dict, Lang } from '../i18n/translations';

// «مدار التبادل بذيل مدبّب» — the approved SkillSync mark (2026-12-20):
// two tapered arcs orbiting one centre, each led by a round head, so the
// exchange/sync reads from the rotation itself, with no arrows.
const LOGO_ARC_A = 'M 96.82 44.37 L 98.32 45.02 L 99.18 45.96 L 99.92 46.98 L 100.57 48.05 L 101.16 49.15 L 101.69 50.28 L 102.18 51.44 L 102.61 52.61 L 103.00 53.81 L 103.34 55.03 L 103.65 56.26 L 103.90 57.51 L 103.98 58.77 L 104.00 60.03 L 103.99 61.30 L 103.94 62.56 L 103.86 63.82 L 103.74 65.08 L 103.58 66.34 L 103.40 67.59 L 103.18 68.83 L 102.92 70.07 L 102.63 71.31 L 102.31 72.53 L 101.95 73.75 L 101.56 74.95 L 101.13 76.15 L 100.67 77.33 L 100.18 78.51 L 99.65 79.66 L 99.10 80.81 L 98.51 81.94 L 97.89 83.05 L 97.24 84.14 L 96.55 85.22 L 95.84 86.28 L 95.10 87.32 L 94.32 88.34 L 93.52 89.33 L 92.69 90.31 L 91.83 91.26 L 90.95 92.19 L 90.04 93.09 L 89.10 93.97 L 88.13 94.82 L 87.15 95.64 L 86.13 96.44 L 85.10 97.21 L 84.04 97.95 L 82.96 98.66 L 81.86 99.34 L 80.74 99.98 L 79.60 100.60 L 78.44 101.18 L 77.27 101.73 L 76.08 102.25 L 74.87 102.73 L 73.65 103.18 L 72.41 103.59 L 71.17 103.97 L 69.91 104.31 L 68.64 104.61 L 67.36 104.88 L 66.07 105.11 L 64.78 105.30 L 63.48 105.46 L 62.17 105.58 L 60.86 105.66 L 59.55 105.70 L 58.24 105.70 L 56.92 105.67 L 55.61 105.59 L 54.30 105.48 L 52.99 105.33 L 51.69 105.14 L 50.39 104.91 L 49.09 104.64 L 47.81 104.34 L 46.53 103.99 L 45.27 103.61 L 44.01 103.20 L 42.77 102.74 L 41.54 102.25 L 40.32 101.72 L 39.13 101.15 L 37.94 100.55 L 36.78 99.92 L 35.64 99.24 L 34.51 98.54 L 33.41 97.80 L 32.33 97.03 L 31.27 96.23 L 30.24 95.39 L 29.23 94.52 L 28.25 93.63 L 27.30 92.70 L 36.14 83.86 L 36.83 84.54 L 37.54 85.20 L 38.27 85.84 L 39.02 86.46 L 39.78 87.05 L 40.56 87.63 L 41.36 88.19 L 42.17 88.72 L 42.99 89.24 L 43.83 89.73 L 44.68 90.19 L 45.55 90.64 L 46.43 91.06 L 47.32 91.46 L 48.22 91.83 L 49.13 92.18 L 50.05 92.50 L 50.98 92.80 L 51.92 93.07 L 52.87 93.32 L 53.82 93.54 L 54.78 93.73 L 55.75 93.90 L 56.72 94.04 L 57.70 94.15 L 58.68 94.24 L 59.66 94.30 L 60.65 94.33 L 61.64 94.33 L 62.62 94.31 L 63.61 94.26 L 64.60 94.17 L 65.59 94.07 L 66.57 93.93 L 67.55 93.77 L 68.53 93.57 L 69.50 93.35 L 70.46 93.10 L 71.42 92.83 L 72.38 92.52 L 73.32 92.19 L 74.26 91.83 L 75.18 91.45 L 76.10 91.03 L 77.00 90.59 L 77.89 90.13 L 78.77 89.63 L 79.64 89.11 L 80.49 88.57 L 81.32 88.00 L 82.14 87.41 L 82.95 86.79 L 83.73 86.15 L 84.50 85.48 L 85.25 84.79 L 85.97 84.08 L 86.68 83.35 L 87.37 82.59 L 88.03 81.82 L 88.68 81.03 L 89.29 80.21 L 89.89 79.38 L 90.46 78.53 L 91.00 77.66 L 91.52 76.78 L 92.02 75.88 L 92.48 74.96 L 92.92 74.03 L 93.34 73.09 L 93.72 72.13 L 94.07 71.17 L 94.40 70.19 L 94.70 69.20 L 94.96 68.21 L 95.20 67.20 L 95.41 66.19 L 95.58 65.17 L 95.73 64.15 L 95.84 63.12 L 95.93 62.09 L 95.98 61.06 L 96.00 60.03 L 95.99 58.99 L 95.97 57.96 L 96.06 56.91 L 96.13 55.86 L 96.18 54.79 L 96.21 53.72 L 96.22 52.64 L 96.22 51.56 L 96.20 50.46 L 96.17 49.34 L 96.14 48.21 L 96.13 47.06 L 96.19 45.85 L 96.82 44.37 Z';
const LOGO_ARC_B = 'M 23.18 75.63 L 21.68 74.98 L 20.82 74.04 L 20.08 73.02 L 19.43 71.95 L 18.84 70.85 L 18.31 69.72 L 17.82 68.56 L 17.39 67.39 L 17.00 66.19 L 16.66 64.97 L 16.35 63.74 L 16.10 62.49 L 16.02 61.23 L 16.00 59.97 L 16.01 58.70 L 16.06 57.44 L 16.14 56.18 L 16.26 54.92 L 16.42 53.66 L 16.60 52.41 L 16.82 51.17 L 17.08 49.93 L 17.37 48.69 L 17.69 47.47 L 18.05 46.25 L 18.44 45.05 L 18.87 43.85 L 19.33 42.67 L 19.82 41.49 L 20.35 40.34 L 20.90 39.19 L 21.49 38.06 L 22.11 36.95 L 22.76 35.86 L 23.45 34.78 L 24.16 33.72 L 24.90 32.68 L 25.68 31.66 L 26.48 30.67 L 27.31 29.69 L 28.17 28.74 L 29.05 27.81 L 29.96 26.91 L 30.90 26.03 L 31.87 25.18 L 32.85 24.36 L 33.87 23.56 L 34.90 22.79 L 35.96 22.05 L 37.04 21.34 L 38.14 20.66 L 39.26 20.02 L 40.40 19.40 L 41.56 18.82 L 42.73 18.27 L 43.92 17.75 L 45.13 17.27 L 46.35 16.82 L 47.59 16.41 L 48.83 16.03 L 50.09 15.69 L 51.36 15.39 L 52.64 15.12 L 53.93 14.89 L 55.22 14.70 L 56.52 14.54 L 57.83 14.42 L 59.14 14.34 L 60.45 14.30 L 61.76 14.30 L 63.08 14.33 L 64.39 14.41 L 65.70 14.52 L 67.01 14.67 L 68.31 14.86 L 69.61 15.09 L 70.91 15.36 L 72.19 15.66 L 73.47 16.01 L 74.73 16.39 L 75.99 16.80 L 77.23 17.26 L 78.46 17.75 L 79.68 18.28 L 80.87 18.85 L 82.06 19.45 L 83.22 20.08 L 84.36 20.76 L 85.49 21.46 L 86.59 22.20 L 87.67 22.97 L 88.73 23.77 L 89.76 24.61 L 90.77 25.48 L 91.75 26.37 L 92.70 27.30 L 83.86 36.14 L 83.17 35.46 L 82.46 34.80 L 81.73 34.16 L 80.98 33.54 L 80.22 32.95 L 79.44 32.37 L 78.64 31.81 L 77.83 31.28 L 77.01 30.76 L 76.17 30.27 L 75.32 29.81 L 74.45 29.36 L 73.57 28.94 L 72.68 28.54 L 71.78 28.17 L 70.87 27.82 L 69.95 27.50 L 69.02 27.20 L 68.08 26.93 L 67.13 26.68 L 66.18 26.46 L 65.22 26.27 L 64.25 26.10 L 63.28 25.96 L 62.30 25.85 L 61.32 25.76 L 60.34 25.70 L 59.35 25.67 L 58.36 25.67 L 57.38 25.69 L 56.39 25.74 L 55.40 25.83 L 54.41 25.93 L 53.43 26.07 L 52.45 26.23 L 51.47 26.43 L 50.50 26.65 L 49.54 26.90 L 48.58 27.17 L 47.62 27.48 L 46.68 27.81 L 45.74 28.17 L 44.82 28.55 L 43.90 28.97 L 43.00 29.41 L 42.11 29.87 L 41.23 30.37 L 40.36 30.89 L 39.51 31.43 L 38.68 32.00 L 37.86 32.59 L 37.05 33.21 L 36.27 33.85 L 35.50 34.52 L 34.75 35.21 L 34.03 35.92 L 33.32 36.65 L 32.63 37.41 L 31.97 38.18 L 31.32 38.97 L 30.71 39.79 L 30.11 40.62 L 29.54 41.47 L 29.00 42.34 L 28.48 43.22 L 27.98 44.12 L 27.52 45.04 L 27.08 45.97 L 26.66 46.91 L 26.28 47.87 L 25.93 48.83 L 25.60 49.81 L 25.30 50.80 L 25.04 51.79 L 24.80 52.80 L 24.59 53.81 L 24.42 54.83 L 24.27 55.85 L 24.16 56.88 L 24.07 57.91 L 24.02 58.94 L 24.00 59.97 L 24.01 61.01 L 24.03 62.04 L 23.94 63.09 L 23.87 64.14 L 23.82 65.21 L 23.79 66.28 L 23.78 67.36 L 23.78 68.44 L 23.80 69.54 L 23.83 70.66 L 23.86 71.79 L 23.87 72.94 L 23.81 74.15 L 23.18 75.63 Z';

export function LogoMark({ size = 40, reversed = false }: { size?: number; reversed?: boolean }) {
  const a = reversed ? '#f5f3ec' : '#173f35';
  const b = reversed ? '#c79a3d' : '#a97a24';
  return (
    <svg width={size} height={size} viewBox="0 0 120 120" aria-hidden="true" focusable="false">
      <path d={LOGO_ARC_A} fill={a} />
      <path d={LOGO_ARC_B} fill={b} />
      <circle cx="88.28" cy="31.72" r="9.5" fill={b} />
      <circle cx="31.72" cy="88.28" r="9.5" fill={a} />
    </svg>
  );
}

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
