import Constants from 'expo-constants';
import type { WeatherForecast } from '@/features/weather/weather';
import { File } from 'expo-file-system';

import { i18n, t } from './i18n';
import type { LongTrail } from '@/features/longTrails/progress';
import type { PersonalPace } from '@/features/pace/personalTime';
import type { MapPoint } from '@/features/points/pointText';
import type { TrailRecord } from '@/features/records/recordText';
import type { TrailCondition, TrailConditionType } from '@/features/conditions/conditionText';
import type { AppNotification } from '@/features/notifications/notificationText';

// ─── Sunucu adresi ──────────────────────────────────────────────────────────────
// Geliştirirken API bilgisayarında çalışıyor. Telefon "localhost" deyince kendisini
// anlar, bilgisayarı değil. Bu yüzden Expo'nun bağlandığı bilgisayar IP'sini
// (ör. 192.168.1.11) alıp API portunu ekliyoruz. İstenirse .env dosyasında
// EXPO_PUBLIC_API_URL=http://... ile elle verilebilir.
const API_PORT = 5083;

function resolveApiUrl() {
  const fromEnv = process.env.EXPO_PUBLIC_API_URL;
  if (fromEnv) return fromEnv.replace(/\/$/, '');

  const host = Constants.expoConfig?.hostUri?.split(':')[0];
  return `http://${host ?? 'localhost'}:${API_PORT}`;
}

export const API_URL = resolveApiUrl();

// ─── Tipler (backend'deki DTO'larla aynı) ───────────────────────────────────────
export type Difficulty = 'Easy' | 'Moderate' | 'Hard';

export type TrailSummary = {
  id: string;
  title: string;
  difficulty: Difficulty;
  distanceMeters: number;
  elevationGainMeters: number;
  hasElevation: boolean; // false: irtifa bilinmiyor (ör. OpenStreetMap rotası), yokuşu 0 diye gösterme
  estimatedMinutes: number;
  durationSeconds: number | null; // gerçek süre; saat bilgisi yoksa null
  startLatitude: number;
  startLongitude: number;
  isPublic: boolean;
  ownerUserName: string | null;
  createdAt: string;
  distanceFromYouMeters: number | null;
  /** Haritada çizilmiş, henüz yürünmemiş rota. */
  isPlanned: boolean;
};

/** Rota listesi ("Yaz rotaları", "Çocuklarla"). trailCount: bakan kişinin görebildiği rotalar. */
export type TrailList = {
  id: string;
  title: string;
  description: string | null;
  isPublic: boolean;
  ownerUserName: string;
  trailCount: number;
  updatedAt: string;
  /** Sadece "listMyLists(trailId)" ile sorulunca dolu: bu listede o rota var mı. */
  containsTrail: boolean | null;
};

export type TrailListDetails = { list: TrailList; isMine: boolean; trails: TrailSummary[] };

export type RecommendationReason = 'SimilarLength' | 'StepUp' | 'Nearby' | 'HighlyRated';

export type RecommendedTrail = {
  trail: TrailSummary;
  reasons: RecommendationReason[];
  averageRating: number | null;
  reviewCount: number;
};

export type Recommendations = {
  items: RecommendedTrail[];
  /** Yürüyüş geçmişine göre mi, yoksa yakındaki beğenilen rotalar mı. */
  personalized: boolean;
  targetDistanceMeters: number | null;
};

export type SaveTrailListRequest = { title: string; description: string | null; isPublic: boolean };

export type TrailDetails = Omit<TrailSummary, 'distanceFromYouMeters'> & {
  description: string | null;
  durationSeconds: number | null;
  pointCount: number;
  isFavorite: boolean; // giriş yapan kullanıcının favorisinde mi (giriş yoksa false)
  /** Sadece yeni kaydedilen yürüyüşte: baştan sona geçtiği bilinen rotaların adları. */
  completedStages?: string[] | null;
};

/** Uzun parkurun bir etabı. 20 km'den uzun etap ikiye bölündüyse part: "1/2". */
export type LongTrailStage = {
  trailId: string;
  number: number;
  part: string | null;
  label: string | null; // "Kavaklıdere – Nazarköy"
  title: string;
  difficulty: Difficulty;
  distanceMeters: number;
  elevationGainMeters: number;
  hasElevation: boolean;
  estimatedMinutes: number;
  walkedAt: string | null;
};

export type LongTrailDetails = { trail: LongTrail; stages: LongTrailStage[] };

export type PeriodStats = {
  trailCount: number;
  distanceMeters: number;
  elevationGainMeters: number;
  durationSeconds: number;
};

export type MonthStats = { year: number; month: number; trailCount: number; distanceMeters: number };

export type TrailStats = {
  allTime: PeriodStats;
  thisMonth: PeriodStats;
  lastMonths: MonthStats[]; // eskiden yeniye, 6 ay
  longest: TrailSummary | null;
  timeZone: string;
};

/** "2026 özetin": bir yılın toplamları, kullanıcının saat dilimine göre. */
export type YearReview = {
  year: number;
  totals: PeriodStats;
  previousYear: PeriodStats;
  months: MonthStats[]; // 12 ay, Ocak-Aralık
  activeDays: number;
  longestStreakDays: number;
  busiestMonth: number | null; // 1-12
  favoriteWeekday: number | null; // 0 Pazar … 6 Cumartesi
  longest: TrailSummary | null;
  highestClimb: TrailSummary | null;
  timeZone: string;
};

export type PagedResult<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

/** GeoJSON: koordinatlar [boylam, enlem, (irtifa)] sırasında! */
export type TrailFeature = {
  type: 'Feature';
  bbox: [west: number, south: number, east: number, north: number];
  geometry: { type: 'LineString'; coordinates: number[][] };
  properties: { id: string; title: string };
};

export type CreateTrailRequest = {
  title: string;
  description?: string | null;
  difficulty?: Difficulty | null; // boş bırakılırsa sunucu önerir
  isPublic: boolean;
  points: { latitude: number; longitude: number; elevation: number | null; time: string }[];
};

/** PUT /api/trails/{id}: hepsi gönderilir (açıklama boşsa silinir). */
export type UpdateTrailRequest = {
  title: string;
  description: string | null;
  difficulty: Difficulty;
  isPublic: boolean;
};

export type NearbyQuery = {
  latitude: number;
  longitude: number;
  radiusKm?: number;
  minLengthKm?: number;
  maxLengthKm?: number;
  difficulties?: Difficulty[];
  pageSize?: number;
};

/** Rotaya eklenmiş fotoğraf. Konum bilinmiyorsa (ya da rotadan uzaksa) haritada gösterilmez. */
export type TrailPhoto = {
  id: string;
  trailId: string;
  latitude: number | null;
  longitude: number | null;
  takenAt: string | null;
  width: number;
  height: number;
  createdAt: string;
  imageUrl: string; // ör. /api/photos/{id}: photoSource() ile kullan
  thumbnailUrl: string;
  userName: string; // ekleyen
  /** Ekleyen ya da rotanın sahibiysem silebilirim (sunucu hesaplıyor). */
  canDelete: boolean;
};

export type PlanTrailRequest = {
  title: string;
  description: string | null;
  difficulty: Difficulty | null; // null: sunucu mesafe ve yokuştan önerir
  isPublic: boolean;
  points: { latitude: number; longitude: number }[];
};

/** Herkese açık profil: sadece herkese açık rotalar, yorumlar ve fotoğraflar sayılır. */
export type UserProfile = {
  userName: string;
  joinedAt: string;
  walkCount: number;
  totalDistanceMeters: number;
  reviewCount: number;
  photoCount: number;
  recentReviews: { trailId: string; trailTitle: string; rating: number; text: string | null; updatedAt: string }[];
  recentPhotos: { id: string; trailId: string; imageUrl: string; thumbnailUrl: string }[];
};

export type { LongTrail, MapPoint, PersonalPace };
export type { TrailRecord, TrailCondition, TrailConditionType, AppNotification };

export type NotificationsPage = { items: AppNotification[]; unreadCount: number; page: number; pageSize: number };

/** Isı haritası: her yürüyüş bir [enlem, boylam] dizisi. bounds = [güney, batı, kuzey, doğu], yürüyüş yoksa null. */
export type TrailHeatmap = {
  walkCount: number;
  totalDistanceMeters: number;
  lines: [number, number][][];
  bounds: [number, number, number, number] | null;
};

/** Fotoğrafla birlikte gönderilen, fotoğrafın kendi bilgilerinden (EXIF) okunan değerler. */
export type PhotoInfo = { latitude?: number; longitude?: number; takenAt?: string };

export type TrailReview = {
  id: string;
  userName: string;
  rating: number; // 1-5
  text: string | null;
  createdAt: string;
  updatedAt: string;
  isMine: boolean;
};

export type TrailReviews = {
  averageRating: number | null; // hiç yorum yoksa null
  reviewCount: number;
  myReview: TrailReview | null; // giriş yapanın kendi yorumu (formu doldurmak için)
  items: TrailReview[]; // son güncellenen önce
  page: number;
  pageSize: number;
};

export type User = {
  id: string;
  userName: string;
  email: string;
  /** E-postaya gelen kod girildi mi. Eski kayıtlı oturumlarda yok olabilir: sunucudan tazelenince gelir. */
  emailConfirmed?: boolean;
  createdAt: string;
};

export type AuthResponse = { accessToken: string; expiresAt: string; user: User };

// ─── Hata ───────────────────────────────────────────────────────────────────────
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number | null, // null = sunucuya hiç ulaşılamadı
    /** Alan bazlı hatalar, ör. { password: ["Şifre en az 8 karakter olmalı."] } */
    readonly fields: Record<string, string[]> = {},
  ) {
    super(message);
  }
}

// ─── Oturum ─────────────────────────────────────────────────────────────────────
// Token'ı auth store'u tutar; burası sadece sorar. (İki dosya birbirini import etmesin diye.)
type AuthHandlers = { getToken: () => string | null; onUnauthorized: (rejectedToken: string) => void };
let authHandlers: AuthHandlers = { getToken: () => null, onUnauthorized: () => {} };

export function setAuthHandlers(handlers: AuthHandlers) {
  authHandlers = handlers;
}

const TIMEOUT_MS = 10_000;

// ─── Uyuyan sunucuyu uyandırma ──────────────────────────────────────────────────
// Yayındaki ücretsiz sunucu 15 dk istek gelmezse uyur; ilk istekte ~1 dk'da uyanır.
// O sırada her istek 10 sn'de zaman aşımına düşmesin diye: bir süredir sunucudan haber
// alınmadıysa önce /health ile (uzun süre tanıyarak) uyandırıp sonra asıl isteği gönderiyoruz.
// Geliştirmede (bilgisayardaki http API) buna gerek yok.
const IS_REMOTE = API_URL.startsWith('https://');
const MAY_BE_ASLEEP_AFTER_MS = 14 * 60_000;
const WAKE_UP_TIMEOUT_MS = 90_000;

let lastContactAt = 0;
let wakingUp: Promise<void> | null = null;

function ensureAwake(): Promise<void> {
  if (!IS_REMOTE || Date.now() - lastContactAt < MAY_BE_ASLEEP_AFTER_MS) return Promise.resolve();
  wakingUp ??= wakeUp().finally(() => {
    wakingUp = null; // aynı anda gelen istekler tek uyandırmayı bekler
  });
  return wakingUp;
}

async function wakeUp() {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), WAKE_UP_TIMEOUT_MS);
  try {
    await fetch(`${API_URL}/health`, { signal: controller.signal });
    lastContactAt = Date.now();
  } catch {
    // ulaşılamadı: asıl istek kendi hatasını anlaşılır biçimde verecek
  } finally {
    clearTimeout(timer);
  }
}

// Uygulama açılır açılmaz uyandırmaya başla; kullanıcı giriş ekranındayken sunucu kalkar.
void ensureAwake();

/** JSON isteği: cevap gövdesini T olarak döner. */
async function request<T>(path: string, init?: RequestInit, timeoutMs = TIMEOUT_MS): Promise<T> {
  const res = await send(path, init, timeoutMs);
  if (res.status === 204) return undefined as T; // "İçerik yok": ör. silme başarılı
  return (await res.json()) as T;
}

/** İsteği gönderir; başarılıysa cevabı olduğu gibi döner, değilse anlaşılır bir ApiError fırlatır. */
async function send(path: string, init?: RequestInit, timeoutMs = TIMEOUT_MS): Promise<Response> {
  await ensureAwake();
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);

  // Giriş yapılmışsa her isteğe "kimlik kartını" ekle: Authorization: Bearer <token>
  const token = authHandlers.getToken();

  let res: Response;
  try {
    res = await fetch(`${API_URL}${path}`, {
      ...init,
      headers: {
        Accept: 'application/json',
        // Sunucu hata mesajlarını (ör. "Şifre hatalı.") bu dilde yazar.
        'Accept-Language': i18n.getLanguage(),
        // FormData (dosya yükleme) için Content-Type'ı fetch kendisi yazar: içinde parça sınırı (boundary) olmalı.
        ...(init?.body instanceof FormData ? {} : { 'Content-Type': 'application/json' }),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...init?.headers,
      },
      signal: controller.signal,
    });
  } catch (e) {
    // Kullanıcıya genel mesaj gösteriyoruz; asıl sebep (zaman aşımı, dosya okunamadı...) geliştirirken terminalde görünsün.
    if (__DEV__) console.warn(`[api] ${init?.method ?? 'GET'} ${path} gönderilemedi:`, e);
    throw new ApiError(
      IS_REMOTE
        ? t.api.unreachable
        : t.api.unreachableDev(API_URL),
      null,
    );
  } finally {
    clearTimeout(timer);
  }

  lastContactAt = Date.now();
  if (res.ok) return res;

  // Token gönderdik ama sunucu kabul etmedi: süresi dolmuş ya da geçersiz → çıkış yap.
  if (res.status === 401 && token) {
    authHandlers.onUnauthorized(token);
    throw new ApiError(t.api.sessionExpired, 401);
  }

  // ASP.NET doğrulama hataları: { errors: { title: ["Rota adı boş olamaz."] } }
  let message = t.api.serverError(res.status);
  let fields: Record<string, string[]> = {};
  let fromServer = false;
  try {
    const body = await res.json();
    fields = (body?.errors as Record<string, string[]> | undefined) ?? {};
    const details = Object.values(fields).flat();
    if (details.length) message = details.join('\n');
    else if (body?.title) message = body.title;
    fromServer = details.length > 0 || !!body?.title;
  } catch {
    // gövde JSON değil, genel mesajla devam
  }
  // İstek sınırının boş 429'u genel mesajla; "Yeni kod için 40 saniye bekle" gibi açıklamalı olan olduğu gibi.
  if (res.status === 429 && !fromServer) message = t.api.tooManyRequests;
  throw new ApiError(message, res.status, fields);
}

// ─── Uç noktalar ────────────────────────────────────────────────────────────────
export const api = {
  register: (body: { userName: string; email: string; password: string }) =>
    request<AuthResponse>('/api/auth/register', { method: 'POST', body: JSON.stringify(body) }),

  login: (body: { login: string; password: string }) =>
    request<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify(body) }),

  me: () => request<User>('/api/auth/me'),

  /** Doğrulama kodunu (tekrar) gönderir. Bir dakika dolmadan istenirse 429 ve "… saniye bekle". */
  sendVerificationCode: () => request<void>('/api/auth/verify-email/send', { method: 'POST' }),

  /** Kod yanlışsa ApiError.fields.code dolu gelir. */
  confirmEmail: (code: string) =>
    request<User>('/api/auth/verify-email', { method: 'POST', body: JSON.stringify({ code }) }),

  /** Hesap varsa e-postasına kod gider. Hesap olmasa da cevap aynı (kimin kayıtlı olduğu öğrenilemesin). */
  forgotPassword: (login: string) =>
    request<void>('/api/auth/forgot-password', { method: 'POST', body: JSON.stringify({ login }) }),

  /** Kod doğruysa şifre değişir, başka telefonlardaki oturumlar kapanır, bu telefon giriş yapmış olur. */
  resetPassword: (body: { login: string; code: string; newPassword: string }) =>
    request<AuthResponse>('/api/auth/reset-password', { method: 'POST', body: JSON.stringify(body) }),

  /** Hesabı ve bütün rotaları kalıcı olarak siler. Şifre yanlışsa ApiError.fields.password dolu gelir. */
  deleteAccount: (password: string) =>
    request<void>('/api/auth/me', { method: 'DELETE', body: JSON.stringify({ password }) }),

  createTrail: (body: CreateTrailRequest) =>
    request<TrailDetails>('/api/trails', { method: 'POST', body: JSON.stringify(body) }),

  getTrail: (id: string) => request<TrailDetails>(`/api/trails/${id}`),

  getTrailPath: (id: string) => request<TrailFeature>(`/api/trails/${id}/path`),

  /** GPX dosyası (XML metni). Dosya adını sunucu verir: Content-Disposition: attachment; filename=... */
  async getTrailGpx(id: string): Promise<{ fileName: string; content: string }> {
    const res = await send(`/api/trails/${id}/gpx`, { headers: { Accept: 'application/gpx+xml' } });
    const disposition = res.headers.get('content-disposition') ?? '';
    const fileName = /filename="?([^";]+)"?/.exec(disposition)?.[1] ?? 'rota.gpx';
    return { fileName, content: await res.text() };
  },

  /** Başka uygulamanın GPX dosyasını yükler. Büyük dosya Wi-Fi'da sürebilir: 60 sn bekle. */
  importGpx: (content: string, options: { isPublic: boolean; fileName: string }) =>
    request<TrailDetails>(
      `/api/trails/import/gpx?${new URLSearchParams({ isPublic: String(options.isPublic), fileName: options.fileName })}`,
      { method: 'POST', body: content, headers: { 'Content-Type': 'application/gpx+xml' } },
      60_000,
    ),

  listTrailPhotos: (trailId: string) => request<TrailPhoto[]>(`/api/trails/${trailId}/photos`),

  /** Telefondaki bir JPEG dosyasını rotaya ekler. Yavaş mobil bağlantıda sürebilir: 60 sn bekle. */
  uploadTrailPhoto(trailId: string, fileUri: string, info: PhotoInfo) {
    const form = new FormData();
    // Expo'nun fetch'i eski React Native biçimini ({ uri, name, type }) kabul etmiyor
    // ("Unsupported FormDataPart implementation"); expo-file-system'in File'ı Blob gibi davranıyor.
    form.append('photo', new File(fileUri));

    const params = new URLSearchParams();
    if (info.latitude != null && info.longitude != null) {
      params.set('lat', String(info.latitude));
      params.set('lon', String(info.longitude));
    }
    if (info.takenAt) params.set('takenAt', info.takenAt);
    const query = params.size ? `?${params}` : '';

    return request<TrailPhoto>(`/api/trails/${trailId}/photos${query}`, { method: 'POST', body: form }, 60_000);
  },

  deletePhoto: (id: string) => request<void>(`/api/photos/${id}`, { method: 'DELETE' }),

  /** Rotanın başlangıcındaki hava (sunucu Open-Meteo'dan alıp 30 dk saklıyor). */
  getTrailWeather: (trailId: string) => request<WeatherForecast>(`/api/trails/${trailId}/weather`),

  listReviews: (trailId: string, page = 1, pageSize = 20) =>
    request<TrailReviews>(`/api/trails/${trailId}/reviews?page=${page}&pageSize=${pageSize}`),

  /** Kendi yorumum: yoksa eklenir, varsa güncellenir. Kendi rotanda ya da kurala uymazsa ApiError.fields dolu. */
  saveReview: (trailId: string, body: { rating: number; text: string | null }) =>
    request<void>(`/api/trails/${trailId}/review`, { method: 'PUT', body: JSON.stringify(body) }),

  deleteReview: (trailId: string) => request<void>(`/api/trails/${trailId}/review`, { method: 'DELETE' }),

  listNotifications: (page = 1, pageSize = 20) =>
    request<NotificationsPage>(`/api/notifications?page=${page}&pageSize=${pageSize}`),

  unreadNotificationCount: () => request<{ count: number }>('/api/notifications/unread-count'),

  /** ids boşsa hepsi okundu olur. */
  markNotificationsRead: (ids: string[] | null) =>
    request<void>('/api/notifications/read', { method: 'POST', body: JSON.stringify({ ids }) }),

  /** Bu telefonun Expo push adresi: bildirimler buraya da gelsin. Metinler Accept-Language dilinde. */
  savePushToken: (token: string) =>
    request<void>('/api/notifications/push-token', { method: 'PUT', body: JSON.stringify({ token }) }),

  /** Çıkışta: bu telefona artık bildirim gitmesin (giriş gerekmez). */
  removePushToken: (token: string) =>
    request<void>('/api/notifications/push-token', { method: 'DELETE', body: JSON.stringify({ token }) }),

  /** Süresi dolmamış yol uyarıları, yeniden eskiye. */
  listConditions: (trailId: string) => request<TrailCondition[]>(`/api/trails/${trailId}/conditions`),

  /** Rotanın 300 m çevresindeki su ve mola noktaları (OpenStreetMap). */
  listTrailPoints: (trailId: string) => request<MapPoint[]>(`/api/trails/${trailId}/points`),

  /** Uzun parkurlar (Likya Yolu, Efeler Yolu…). Giriş yapılmışsa kaç etabını yürüdüğüm. */
  listLongTrails: () => request<LongTrail[]>('/api/long-trails'),

  getLongTrail: (key: string) => request<LongTrailDetails>(`/api/long-trails/${encodeURIComponent(key)}`),

  /** "Bu etabı yürüdüm" işareti (yürüyüş kaydedilince kendiliğinden de konur). */
  markStageWalked: (trailId: string) => request<void>(`/api/trails/${trailId}/walked`, { method: 'PUT' }),

  unmarkStageWalked: (trailId: string) => request<void>(`/api/trails/${trailId}/walked`, { method: 'DELETE' }),

  /** Aynı türden bildirimim varsa tazelenir. Konum rotadan uzaksa ApiError.fields.location dolu. */
  reportCondition: (
    trailId: string,
    body: { type: TrailConditionType; note: string | null; latitude: number | null; longitude: number | null },
  ) => request<TrailCondition>(`/api/trails/${trailId}/conditions`, { method: 'POST', body: JSON.stringify(body) }),

  /** Bildiren ya da rotanın sahibi silebilir. */
  deleteCondition: (id: string) => request<void>(`/api/conditions/${id}`, { method: 'DELETE' }),

  /** Favoriler, son eklenen önce. */
  listFavorites: (page = 1, pageSize = 20) =>
    request<PagedResult<TrailSummary>>(`/api/trails/favorites?page=${page}&pageSize=${pageSize}`),

  addFavorite: (trailId: string) => request<void>(`/api/trails/${trailId}/favorite`, { method: 'PUT' }),

  removeFavorite: (trailId: string) => request<void>(`/api/trails/${trailId}/favorite`, { method: 'DELETE' }),

  /** planned: true = sadece planladıklarım, false = sadece yürüdüklerim. */
  listMyTrails: (page = 1, pageSize = 20, planned?: boolean) =>
    request<PagedResult<TrailSummary>>(
      `/api/trails/mine?page=${page}&pageSize=${pageSize}${planned == null ? '' : `&planned=${planned}`}`,
    ),

  /**
   * Haritada çizilen rotayı kaydeder. Sunucu noktalar arasını doldurup yüksekliği uydu verisinden alır:
   * birkaç saniye sürebilir.
   */
  planTrail: (body: PlanTrailRequest) =>
    request<TrailDetails>('/api/trails/plan', { method: 'POST', body: JSON.stringify(body) }, 60_000),

  /** Ay sınırları telefonun saat dilimine göre hesaplansın diye onu da gönderiyoruz (ör. Europe/Istanbul). */
  getMyStats: () => {
    const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
    return request<TrailStats>(`/api/trails/mine/stats${tz ? `?tz=${encodeURIComponent(tz)}` : ''}`);
  },

  /** Yıllık özet. year verilmezse bu yıl. Yıl sınırı telefonun saat dilimine göre. */
  getMyYear: (year?: number) => {
    const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
    const params = new URLSearchParams();
    if (year) params.set('year', String(year));
    if (tz) params.set('tz', tz);
    return request<YearReview>(`/api/trails/mine/year?${params.toString()}`);
  },

  /** "Senin için" önerileri. Konum verilmezse sunucu son yürüyüşün başladığı yere göre önerir. */
  recommendTrails(near?: { latitude: number; longitude: number }) {
    const params = near ? `?lat=${near.latitude}&lon=${near.longitude}` : '';
    return request<Recommendations>(`/api/trails/recommended${params}`);
  },

  /** Kendi listelerim. trailId verilirse her listede o rota var mı (containsTrail). */
  listMyLists: (trailId?: string) =>
    request<TrailList[]>(`/api/lists/mine${trailId ? `?trailId=${trailId}` : ''}`),

  getList: (id: string) => request<TrailListDetails>(`/api/lists/${id}`),

  createList: (body: SaveTrailListRequest) =>
    request<TrailList>('/api/lists', { method: 'POST', body: JSON.stringify(body) }),

  updateList: (id: string, body: SaveTrailListRequest) =>
    request<TrailList>(`/api/lists/${id}`, { method: 'PUT', body: JSON.stringify(body) }),

  deleteList: (id: string) => request<void>(`/api/lists/${id}`, { method: 'DELETE' }),

  addTrailToList: (listId: string, trailId: string) =>
    request<void>(`/api/lists/${listId}/trails/${trailId}`, { method: 'PUT' }),

  removeTrailFromList: (listId: string, trailId: string) =>
    request<void>(`/api/lists/${listId}/trails/${trailId}`, { method: 'DELETE' }),

  /** Bir kullanıcının herkese açık listeleri (profil ekranı). */
  listUserLists: (userName: string) => request<TrailList[]>(`/api/users/${encodeURIComponent(userName)}/lists`),

  getUserProfile: (userName: string) => request<UserProfile>(`/api/users/${encodeURIComponent(userName)}`),

  listUserTrails: (userName: string, page = 1, pageSize = 20) =>
    request<PagedResult<TrailSummary>>(
      `/api/users/${encodeURIComponent(userName)}/trails?page=${page}&pageSize=${pageSize}`,
    ),

  /** Bu yürüyüşüm, aynı rotadaki önceki yürüyüşlerimle karşılaştırıldığında. Sadece kendi yürüyüşlerim. */
  getTrailRecord: (trailId: string) => request<TrailRecord>(`/api/trails/${trailId}/record`),

  /** Kişisel hızım: tahmini süreyle çarpılacak katsayı (3 yürüyüşten azsa null). */
  getMyPace: () => request<PersonalPace>('/api/trails/mine/pace'),

  /** Bütün yürüyüşlerimin sadeleştirilmiş çizgileri (gizliler dahil). */
  getMyHeatmap: () => request<TrailHeatmap>('/api/trails/mine/heatmap', {}, 60_000),

  /** Ad, açıklama, zorluk ve gizlilik değişir; çizgi ve ölçümler aynı kalır. Sadece sahibi. */
  updateTrail: (id: string, body: UpdateTrailRequest) =>
    request<TrailDetails>(`/api/trails/${id}`, { method: 'PUT', body: JSON.stringify(body) }),

  deleteTrail: (id: string) => request<void>(`/api/trails/${id}`, { method: 'DELETE' }),

  /** İsimle arama. Konum verilirse aynı derecede eşleşenlerden yakın olan önce, uzaklığıyla. */
  searchByName(text: string, near?: { latitude: number; longitude: number }, pageSize = 8) {
    const params = new URLSearchParams({ q: text, pageSize: String(pageSize) });
    if (near) {
      params.set('lat', String(near.latitude));
      params.set('lon', String(near.longitude));
    }
    return request<PagedResult<TrailSummary>>(`/api/trails/search?${params}`);
  },

  searchNearby(q: NearbyQuery) {
    const params = new URLSearchParams({ lat: String(q.latitude), lon: String(q.longitude) });
    if (q.radiusKm) params.set('radiusKm', String(q.radiusKm));
    if (q.minLengthKm != null) params.set('minLengthKm', String(q.minLengthKm));
    if (q.maxLengthKm != null) params.set('maxLengthKm', String(q.maxLengthKm));
    if (q.pageSize) params.set('pageSize', String(q.pageSize));
    q.difficulties?.forEach((d) => params.append('difficulty', d));
    return request<PagedResult<TrailSummary>>(`/api/trails/nearby?${params}`);
  },
};

/**
 * <Image source={photoSource(photo.thumbnailUrl)} />. Gizli rotanın fotoğrafını sunucu sadece sahibine
 * verir; resim isteğine de "kimlik kartı" (token) eklenir.
 */
export function photoSource(path: string) {
  const token = authHandlers.getToken();
  return { uri: `${API_URL}${path}`, headers: token ? { Authorization: `Bearer ${token}` } : undefined };
}
