// Yol durumu bildirimleri için saf yardımcılar: türler, gruplama, "2 gün önce".
// Uygulamanın geri kalanını import etmez: Node'un test aracıyla test ediliyor.

export type TrailConditionType =
  | 'Closed'
  | 'Muddy'
  | 'FallenTree'
  | 'Overgrown'
  | 'Damaged'
  | 'SnowIce'
  | 'NoWater'
  | 'Other';

/** Sunucunun cevabı (GET /api/trails/{id}/conditions). */
export type TrailCondition = {
  id: string;
  type: TrailConditionType;
  note: string | null;
  userName: string;
  createdAt: string;
  expiresAt: string;
  latitude: number | null;
  longitude: number | null;
  canDelete: boolean; // bildiren ya da rotanın sahibiysem
};

/** Formdaki sıra ve simgeler. */
export const CONDITION_TYPES: { type: TrailConditionType; emoji: string }[] = [
  { type: 'Closed', emoji: '⛔' },
  { type: 'Damaged', emoji: '🌉' },
  { type: 'FallenTree', emoji: '🌳' },
  { type: 'Muddy', emoji: '🟤' },
  { type: 'Overgrown', emoji: '🌿' },
  { type: 'SnowIce', emoji: '❄️' },
  { type: 'NoWater', emoji: '🚱' },
  { type: 'Other', emoji: '⚠️' },
];

export function conditionEmoji(type: TrailConditionType) {
  return CONDITION_TYPES.find((c) => c.type === type)?.emoji ?? '⚠️';
}

/** Yolu kullanılmaz yapanlar: kırmızıyla gösterilir, takip ekranında da uyarılır. */
export function isSerious(type: TrailConditionType) {
  return type === 'Closed' || type === 'Damaged';
}

export type ConditionGroup = { type: TrailConditionType; count: number; latest: TrailCondition };

/**
 * Aynı türü bildirenleri tek satırda toplar ("⛔ Yol kapalı · 3 kişi · 2 gün önce").
 * Ciddi olanlar önce, sonra en yeni bildirilen. Liste sunucudan yeniden eskiye gelir.
 */
export function groupConditions(list: TrailCondition[]): ConditionGroup[] {
  const groups = new Map<TrailConditionType, ConditionGroup>();
  for (const c of list) {
    const group = groups.get(c.type);
    if (!group) groups.set(c.type, { type: c.type, count: 1, latest: c });
    else {
      group.count++;
      if (Date.parse(c.createdAt) > Date.parse(group.latest.createdAt)) group.latest = c;
    }
  }
  return [...groups.values()].sort(
    (a, b) =>
      Number(isSerious(b.type)) - Number(isSerious(a.type)) ||
      Date.parse(b.latest.createdAt) - Date.parse(a.latest.createdAt),
  );
}

export type AgoStrings = {
  justNow: string;
  minutesAgo: (n: number) => string;
  hoursAgo: (n: number) => string;
  daysAgo: (n: number) => string;
};

/** "az önce", "12 dk önce", "3 sa önce", "2 gün önce". */
export function timeAgo(iso: string, nowMs: number, s: AgoStrings) {
  const minutes = Math.floor((nowMs - Date.parse(iso)) / 60_000);
  if (minutes < 1) return s.justNow;
  if (minutes < 60) return s.minutesAgo(minutes);
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return s.hoursAgo(hours);
  return s.daysAgo(Math.floor(hours / 24));
}

/** Uyarının kalkmasına kaç gün var (en az 1: "bugün kalkıyor" yerine "1 gün"). */
export function daysLeft(expiresAt: string, nowMs: number) {
  return Math.max(1, Math.ceil((Date.parse(expiresAt) - nowMs) / 86_400_000));
}
