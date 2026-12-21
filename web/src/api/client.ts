// Typed API client. The base URL defaults to the Vite dev proxy (/api);
// set VITE_API_BASE for a deployed API origin.
const BASE = (import.meta.env.VITE_API_BASE as string | undefined) ?? '';

export interface UserDto {
  id: string; username: string; email: string; displayName: string; city: string;
  bio: string; avatarColor: string; isAdmin: boolean; averageRating: number;
  ratingsCount: number; completedCount: number; createdAtUtc: string;
  professionalTitle: string; phone: string; publicSlug: string; accentColor: string;
  coverImageUrl: string; showEmail: boolean; showPhone: boolean; hasUploadedCv: boolean;
  moderationStatus: string;
}
export interface AuthResponse { token: string; user: UserDto; actions: string[] }
export interface SkillDto { id: string; nameAr: string; nameEn: string; category: string }
export interface UserSkillDto {
  id: string; skillId: string; nameAr: string; nameEn: string; category: string;
  direction: string; level: string; description: string;
  indicativePrice: number | null; priceCurrency: string | null;
}
export interface PortfolioItemDto {
  id: string; title: string; description: string; imageUrl: string; linkUrl: string;
  sortOrder: number; isPinned: boolean; relatedSkillIds: string[]; relatedSkillNames: string[];
}
export interface ExperienceDto {
  id: string; title: string; organization: string; location: string;
  startYearMonth: string; endYearMonth: string; isCurrent: boolean;
  description: string; sortOrder: number;
}
export interface ProfileLayoutDto {
  sectionOrder: string[]; hiddenSections: string[]; accentColor: string;
  coverImageUrl: string; professionalTitle: string; publicSlug: string;
}
export interface RatingDto {
  id: string; requestId: string; raterId: string; raterName: string; rateeId: string;
  stars: number; comment: string; createdAtUtc: string;
}
export interface PublicProfileDto {
  user: UserDto; offered: UserSkillDto[]; wanted: UserSkillDto[];
  portfolio: PortfolioItemDto[]; ratings: RatingDto[]; isBlockedByMe: boolean;
  experiences: ExperienceDto[]; layout: ProfileLayoutDto;
}
export interface DiscoveryCardDto {
  user: UserDto; offered: UserSkillDto[]; wanted: UserSkillDto[];
  matchScore: number; matchReason: string;
}
export interface RequestDto {
  id: string; requesterId: string; requesterName: string; targetProviderId: string | null;
  skillId: string; skillNameAr: string; skillNameEn: string; title: string;
  description: string; exchangeOffer: string; city: string; status: string;
  providerId: string | null; providerName: string | null; offersCount: number;
  createdAtUtc: string; completedAtUtc: string | null;
  compensationType: string; budgetAmount: number | null; budgetCurrency: string | null;
  agreedAmount: number | null; agreedCurrency: string | null; agreedExchangeTerms: string;
  requesterConfirmed: boolean; providerConfirmed: boolean;
  offerDeadlineUtc: string | null; isBiddingOpen: boolean; isPendingReview: boolean;
}
export interface OfferDto {
  id: string; requestId: string; providerId: string; providerName: string;
  providerCity: string; providerRating: number; message: string;
  exchangeTerms: string; status: string; createdAtUtc: string;
  compensationType: string; priceAmount: number | null; priceCurrency: string | null;
  deliveryDays: number; terms: string; providerRatingsCount: number;
}
export interface RequestDetailDto {
  request: RequestDto; offers: OfferDto[]; canMessage: boolean;
  canRate: boolean; hasRated: boolean;
}
export interface MessageDto {
  id: string; requestId: string; senderId: string; senderName: string; body: string;
  createdAtUtc: string; isMine: boolean; readAtUtc: string | null;
  attachmentFileName: string | null; attachmentContentType: string | null;
  attachmentSizeBytes: number | null;
}
export interface LandingDto {
  providersCount: number; skillsCount: number; openRequestsCount: number;
  completedCount: number;
  featuredProviders: { displayName: string; city: string; professionalTitle: string;
    averageRating: number; ratingsCount: number; offeredSkills: string[] }[];
  openRequests: { title: string; skillNameAr: string; city: string;
    compensationType: string; budgetAmount: number | null; budgetCurrency: string | null }[];
  skillCategories: string[];
}
export interface AdminInsightsDto {
  last14Days: { date: string; newUsers: number; newRequests: number;
    newOffers: number; newMessages: number }[];
  pendingReviewUsers: number; openAbuseFlags: number; completionRate: number;
  averageRating: number; newUsersLast7Days: number; newRequestsLast7Days: number;
  activeUsersLast7Days: number;
}
export interface AbuseFlagDto {
  id: string; kind: string; userAId: string; userAName: string; userBId: string;
  userBName: string; detail: string; status: string; createdAtUtc: string;
}
export interface NotificationDto {
  id: string; kind: string; title: string; body: string;
  relatedRequestId: string | null; createdAtUtc: string; isRead: boolean;
}
export interface ReportDto {
  id: string; reporterId: string; reporterName: string; reportedUserId: string;
  reportedName: string; relatedRequestId: string | null; reason: string;
  status: string; adminNote: string; createdAtUtc: string;
}
export interface AdminUserDto {
  id: string; username: string; displayName: string; city: string; isAdmin: boolean;
  isSuspended: boolean; isHidden: boolean; requestsCount: number;
  reportsAgainst: number; createdAtUtc: string;
}
export interface AdminStatsDto {
  users: number; skills: number; openRequests: number; inProgressRequests: number;
  completedRequests: number; offers: number; messages: number; ratings: number;
  openReports: number; systemLogs: number;
}
export interface SystemLogDto {
  id: string; timestampUtc: string; level: string; category: string; message: string;
  exceptionType: string | null; requestMethod: string | null;
  requestPath: string | null; statusCode: number | null; userId: string | null;
}

export class ApiError extends Error {
  constructor(public code: string, message: string) { super(message); }
}

let token: string | null = localStorage.getItem('skillsync.token');
export const setToken = (t: string | null) => {
  token = t;
  if (t) localStorage.setItem('skillsync.token', t);
  else localStorage.removeItem('skillsync.token');
};
export const getToken = () => token;

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(`${BASE}${path}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await res.text();
  const data = text ? JSON.parse(text) : null;
  if (!res.ok) {
    throw new ApiError(data?.code ?? 'error', data?.message ?? `HTTP ${res.status}`);
  }
  return data as T;
}

async function downloadBlob(path: string, fallbackName: string): Promise<void> {
  const res = await fetch(`${BASE}${path}`, {
    headers: token ? { Authorization: `Bearer ${token}` } : {},
  });
  if (!res.ok) {
    const data = await res.json().catch(() => null);
    throw new ApiError(data?.code ?? 'error', data?.message ?? `HTTP ${res.status}`);
  }
  const disposition = res.headers.get('Content-Disposition') ?? '';
  const match = disposition.match(/filename="?([^";]+)"?/);
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = match?.[1] ?? fallbackName;
  a.click();
  URL.revokeObjectURL(url);
}

export const api = {
  register: (b: unknown) => call<AuthResponse>('POST', '/api/auth/register', b),
  login: (b: unknown) => call<AuthResponse>('POST', '/api/auth/login', b),
  me: () => call<UserDto>('GET', '/api/auth/me'),
  externalProviders: () =>
    call<{ provider: string; configured: boolean }[]>('GET', '/api/auth/external/providers'),
  externalStartUrl: (provider: string) => `${BASE}/api/auth/external/${provider}/start`,
  skills: () => call<SkillDto[]>('GET', '/api/skills'),
  suggestSkills: (q: string) =>
    call<SkillDto[]>('GET', `/api/skills/suggest?q=${encodeURIComponent(q)}`),
  landing: () => call<LandingDto>('GET', '/api/public/landing'),
  profile: (id: string) => call<PublicProfileDto>('GET', `/api/profiles/${id}`),
  updateProfile: (b: unknown) => call<UserDto>('PUT', '/api/profile', b),
  upsertSkill: (b: unknown) => call<UserSkillDto>('POST', '/api/profile/skills', b),
  removeSkill: (id: string) => call<unknown>('DELETE', `/api/profile/skills/${id}`),
  addPortfolio: (b: unknown) => call<PortfolioItemDto>('POST', '/api/profile/portfolio', b),
  updatePortfolio: (id: string, b: unknown) =>
    call<PortfolioItemDto>('PUT', `/api/profile/portfolio/${id}`, b),
  removePortfolio: (id: string) => call<unknown>('DELETE', `/api/profile/portfolio/${id}`),
  reorderPortfolio: (orderedIds: string[]) =>
    call<unknown>('POST', '/api/profile/portfolio/reorder', { orderedIds }),
  pinPortfolio: (id: string, pinned: boolean) =>
    call<PortfolioItemDto>(pinned ? 'POST' : 'DELETE', `/api/profile/portfolio/${id}/pin`),
  updateLayout: (b: unknown) => call<ProfileLayoutDto>('PUT', '/api/profile/layout', b),
  profileBySlug: (slug: string) => call<PublicProfileDto>('GET', `/api/p/${encodeURIComponent(slug)}`),
  addExperience: (b: unknown) => call<ExperienceDto>('POST', '/api/profile/experiences', b),
  updateExperience: (id: string, b: unknown) =>
    call<ExperienceDto>('PUT', `/api/profile/experiences/${id}`, b),
  removeExperience: (id: string) => call<unknown>('DELETE', `/api/profile/experiences/${id}`),
  reorderExperiences: (orderedIds: string[]) =>
    call<unknown>('POST', '/api/profile/experiences/reorder', { orderedIds }),
  uploadCv: async (file: File): Promise<unknown> => {
    const form = new FormData();
    form.append('file', file);
    const res = await fetch(`${BASE}/api/profile/cv`, {
      method: 'POST',
      headers: token ? { Authorization: `Bearer ${token}` } : {},
      body: form,
    });
    if (!res.ok) {
      const data = await res.json().catch(() => null);
      throw new ApiError(data?.code ?? 'error', data?.message ?? `HTTP ${res.status}`);
    }
    return res.json().catch(() => null);
  },
  removeCv: () => call<unknown>('DELETE', '/api/profile/cv'),
  downloadUploadedCv: (userId: string) => downloadBlob(`/api/profiles/${userId}/cv`, 'cv.pdf'),
  generateCv: (format: 'pdf' | 'docx') =>
    downloadBlob(`/api/profile/cv/generate?format=${format}`, `cv.${format}`),
  discovery: (params: URLSearchParams) =>
    call<DiscoveryCardDto[]>('GET', `/api/discovery?${params.toString()}`),
  matches: () => call<DiscoveryCardDto[]>('GET', '/api/discovery/matches'),
  createRequest: (b: unknown) => call<RequestDto>('POST', '/api/requests', b),
  openRequests: (params: URLSearchParams) =>
    call<RequestDto[]>('GET', `/api/requests/open?${params.toString()}`),
  myRequests: () => call<RequestDto[]>('GET', '/api/requests/mine'),
  requestDetail: (id: string) => call<RequestDetailDto>('GET', `/api/requests/${id}`),
  createOffer: (id: string, b: unknown) => call<OfferDto>('POST', `/api/requests/${id}/offers`, b),
  acceptOffer: (id: string, offerId: string) =>
    call<RequestDto>('POST', `/api/requests/${id}/offers/${offerId}/accept`),
  rejectOffer: (id: string, offerId: string) =>
    call<unknown>('POST', `/api/requests/${id}/offers/${offerId}/reject`),
  withdrawOffer: (offerId: string) =>
    call<unknown>('POST', `/api/requests/offers/${offerId}/withdraw`),
  completeRequest: (id: string) => call<RequestDto>('POST', `/api/requests/${id}/complete`),
  cancelRequest: (id: string, reason: string) =>
    call<RequestDto>('POST', `/api/requests/${id}/cancel`, { reason }),
  messages: (id: string) => call<MessageDto[]>('GET', `/api/requests/${id}/messages`),
  sendMessage: (id: string, body: string) =>
    call<MessageDto>('POST', `/api/requests/${id}/messages`, { body }),
  sendMessageWithAttachment: async (id: string, body: string, file: File): Promise<MessageDto> => {
    const form = new FormData();
    form.append('body', body);
    form.append('file', file);
    const res = await fetch(`${BASE}/api/requests/${id}/messages/attachment`, {
      method: 'POST',
      headers: token ? { Authorization: `Bearer ${token}` } : {},
      body: form,
    });
    const data = await res.json().catch(() => null);
    if (!res.ok) throw new ApiError(data?.code ?? 'error', data?.message ?? `HTTP ${res.status}`);
    return data as MessageDto;
  },
  attachmentUrl: async (messageId: string): Promise<string> => {
    const res = await fetch(`${BASE}/api/requests/messages/${messageId}/attachment`, {
      headers: token ? { Authorization: `Bearer ${token}` } : {},
    });
    if (!res.ok) throw new ApiError('error', `HTTP ${res.status}`);
    return URL.createObjectURL(await res.blob());
  },
  rate: (id: string, stars: number, comment: string) =>
    call<RatingDto>('POST', `/api/requests/${id}/rating`, { stars, comment }),
  notifications: () => call<NotificationDto[]>('GET', '/api/notifications'),
  markNotificationsRead: () => call<unknown>('POST', '/api/notifications/read'),
  report: (b: unknown) => call<ReportDto>('POST', '/api/reports', b),
  block: (userId: string) => call<unknown>('POST', `/api/blocks/${userId}`),
  unblock: (userId: string) => call<unknown>('DELETE', `/api/blocks/${userId}`),
  adminStats: () => call<AdminStatsDto>('GET', '/api/admin/stats'),
  adminReports: (status?: string) =>
    call<ReportDto[]>('GET', `/api/admin/reports${status ? `?status=${status}` : ''}`),
  resolveReport: (id: string, status: string, adminNote: string) =>
    call<ReportDto>('POST', `/api/admin/reports/${id}/resolve`, { status, adminNote }),
  adminUsers: (query?: string) =>
    call<AdminUserDto[]>('GET', `/api/admin/users${query ? `?query=${encodeURIComponent(query)}` : ''}`),
  adminUserAction: (id: string, action: string) =>
    call<unknown>('POST', `/api/admin/users/${id}/${action}`),
  adminHideRequest: (id: string) => call<unknown>('POST', `/api/admin/requests/${id}/hide`),
  adminCreateSkill: (b: unknown) => call<SkillDto>('POST', '/api/admin/skills', b),
  adminLogs: () => call<SystemLogDto[]>('GET', '/api/admin/logs?take=50'),
  adminInsights: () => call<AdminInsightsDto>('GET', '/api/admin/insights'),
  adminReviewQueue: () => call<AdminUserDto[]>('GET', '/api/admin/review-queue'),
  adminAbuseFlags: () => call<AbuseFlagDto[]>('GET', '/api/admin/abuse-flags'),
  adminResolveAbuseFlag: (id: string, status: string) =>
    call<unknown>('POST', `/api/admin/abuse-flags/${id}/resolve`, { status }),
};
