import Constants from 'expo-constants';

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
  estimatedMinutes: number;
  startLatitude: number;
  startLongitude: number;
  isPublic: boolean;
  ownerUserName: string | null;
  createdAt: string;
  distanceFromYouMeters: number | null;
};

export type TrailDetails = Omit<TrailSummary, 'distanceFromYouMeters'> & {
  description: string | null;
  durationSeconds: number | null;
  pointCount: number;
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

export type NearbyQuery = {
  latitude: number;
  longitude: number;
  radiusKm?: number;
  minLengthKm?: number;
  maxLengthKm?: number;
  difficulties?: Difficulty[];
  pageSize?: number;
};

// ─── Hata ───────────────────────────────────────────────────────────────────────
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number | null, // null = sunucuya hiç ulaşılamadı
  ) {
    super(message);
  }
}

const TIMEOUT_MS = 10_000;

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);

  let res: Response;
  try {
    res = await fetch(`${API_URL}${path}`, {
      ...init,
      headers: { Accept: 'application/json', 'Content-Type': 'application/json', ...init?.headers },
      signal: controller.signal,
    });
  } catch {
    throw new ApiError(`Sunucuya ulaşılamadı (${API_URL}). API çalışıyor mu, telefon ile bilgisayar aynı Wi-Fi'da mı?`, null);
  } finally {
    clearTimeout(timer);
  }

  if (res.ok) return (await res.json()) as T;

  // ASP.NET doğrulama hataları: { errors: { title: ["Rota adı boş olamaz."] } }
  let message = `Sunucu hatası (${res.status})`;
  try {
    const body = await res.json();
    const details = body?.errors ? Object.values(body.errors as Record<string, string[]>).flat() : [];
    if (details.length) message = details.join('\n');
    else if (body?.title) message = body.title;
  } catch {
    // gövde JSON değil, genel mesajla devam
  }
  throw new ApiError(message, res.status);
}

// ─── Uç noktalar ────────────────────────────────────────────────────────────────
export const api = {
  createTrail: (body: CreateTrailRequest) =>
    request<TrailDetails>('/api/trails', { method: 'POST', body: JSON.stringify(body) }),

  getTrailPath: (id: string) => request<TrailFeature>(`/api/trails/${id}/path`),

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
