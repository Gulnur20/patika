// Yürüyüş planı: gün/saat seçimi ve hatırlatma zamanı. Hiçbir şey import etmiyor: Node ile test ediliyor.
// Metinler parametre (s): uygulama o anki dilin metinlerini verir, testler Türkçesini.

export type PlannedWalk = {
  trailId: string;
  title: string;
  /** Ortalama süre (dk): gün batımı uyarısı için. */
  estimatedMinutes: number;
  startsAt: string; // ISO
  /** Telefona kurulan hatırlatmanın kimliği; izin yoksa ya da çok yakınsa null. */
  reminderId: string | null;
};

export type DayStrings = { today: string; tomorrow: string; weekdays: readonly string[]; months: readonly string[] };

export const MINUTE_STEP = 30;

/** Yürüyüş başladıktan bu kadar sonra plan listeden düşer. */
const KEEP_AFTER_START_MS = 12 * 3_600_000;

const midnight = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate());

/** Bugünden başlayarak seçilebilir günler (gece yarısı, telefonun saatiyle). */
export function dayOptions(now: Date, count: number): Date[] {
  return Array.from({ length: count }, (_, i) => new Date(now.getFullYear(), now.getMonth(), now.getDate() + i));
}

/** Kaç takvim günü sonra (yaz saati değişse de doğru). */
export function daysUntil(date: Date, now: Date) {
  return Math.round((midnight(date).getTime() - midnight(now).getTime()) / 86_400_000);
}

export function sameDay(a: Date, b: Date) {
  return midnight(a).getTime() === midnight(b).getTime();
}

/** "Bugün", "Yarın" ya da "Cmt 2 Oca". */
export function dayText(date: Date, now: Date, s: DayStrings) {
  const days = daysUntil(date, now);
  if (days === 0) return s.today;
  if (days === 1) return s.tomorrow;
  return `${s.weekdays[date.getDay()]} ${date.getDate()} ${s.months[date.getMonth()]}`;
}

export function clockText(date: Date) {
  return `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`;
}

/** Günün dakikası (0–1439) → o günün o saati. */
export function atMinute(day: Date, minuteOfDay: number) {
  return new Date(day.getFullYear(), day.getMonth(), day.getDate(), Math.floor(minuteOfDay / 60), minuteOfDay % 60);
}

/** Saat düğmeleri: yarım saat ileri/geri, gece yarısında başa döner. */
export function stepMinute(minuteOfDay: number, direction: 1 | -1) {
  return (minuteOfDay + direction * MINUTE_STEP + 1440) % 1440;
}

/**
 * Hatırlatma ne zaman gelsin: bir gün önce akşam 19:00 (çanta hazırlamaya vakit kalsın). O saat geçtiyse
 * yürüyüşten 2 saat önce. O da geçtiyse null: hatırlatmaya gerek yok.
 */
export function reminderTime(startsAt: Date, now: Date): Date | null {
  const eveningBefore = new Date(startsAt.getFullYear(), startsAt.getMonth(), startsAt.getDate() - 1, 19);
  if (eveningBefore > now) return eveningBefore;
  const twoHoursBefore = new Date(startsAt.getTime() - 2 * 3_600_000);
  return twoHoursBefore > now ? twoHoursBefore : null;
}

/** Zamanı geçmemiş planlar, en yakın olan önce. */
export function upcoming(plans: readonly PlannedWalk[], now: Date): PlannedWalk[] {
  return plans
    .filter((p) => Date.parse(p.startsAt) + KEEP_AFTER_START_MS > now.getTime())
    .sort((a, b) => Date.parse(a.startsAt) - Date.parse(b.startsAt));
}

/** "2027-01-02": hava tahminindeki günü bulmak için. */
export function dateKey(date: Date) {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}
