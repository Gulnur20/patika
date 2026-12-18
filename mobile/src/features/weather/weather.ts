// Hava durumunu kartta göstermek için küçük yardımcılar. Hiçbir şey import etmiyor: Node ile test ediliyor.

export type DailyWeather = {
  date: string; // "2026-12-18" (rotanın yerel günü)
  weatherCode: number | null;
  maxC: number | null;
  minC: number | null;
  precipitationProbability: number | null; // %
  windMaxKmh: number | null;
  sunrise: string | null; // "2026-12-18T08:14:00+03:00"
  sunset: string | null;
};

export type WeatherForecast = {
  current: { time: string; temperatureC: number; weatherCode: number; windKmh: number | null } | null;
  days: DailyWeather[];
  timeZone: string;
};

/** WMO hava kodu → simge ve kısa Türkçe ad. https://open-meteo.com/en/docs (WMO Weather interpretation codes) */
export function describeWeather(code: number | null): { emoji: string; text: string } {
  if (code === null) return { emoji: '❔', text: 'Bilinmiyor' };
  if (code === 0) return { emoji: '☀️', text: 'Açık' };
  if (code === 1) return { emoji: '🌤️', text: 'Az bulutlu' };
  if (code === 2) return { emoji: '⛅', text: 'Parçalı bulutlu' };
  if (code === 3) return { emoji: '☁️', text: 'Kapalı' };
  if (code === 45 || code === 48) return { emoji: '🌫️', text: 'Sis' };
  if (code >= 51 && code <= 57) return { emoji: '🌦️', text: 'Çisenti' };
  if (code >= 61 && code <= 67) return { emoji: '🌧️', text: 'Yağmur' };
  if (code >= 71 && code <= 77) return { emoji: '🌨️', text: 'Kar' };
  if (code >= 80 && code <= 82) return { emoji: '🌦️', text: 'Sağanak' };
  if (code === 85 || code === 86) return { emoji: '🌨️', text: 'Kar sağanağı' };
  if (code >= 95) return { emoji: '⛈️', text: 'Fırtına' };
  return { emoji: '❔', text: 'Bilinmiyor' };
}

const WEEKDAYS = ['Paz', 'Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt'];

/** "Bugün", "Yarın" ya da "Cmt". index = tahmindeki sıra (0 = rotanın bugünü). */
export function dayLabel(date: string, index: number) {
  if (index === 0) return 'Bugün';
  if (index === 1) return 'Yarın';
  const [y, m, d] = date.split('-').map(Number);
  return WEEKDAYS[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
}

/** "2026-12-18T17:51:00+03:00" → "17:51": rotanın yerel saati, telefonun saat diliminden bağımsız. */
export function localClock(iso: string) {
  return iso.slice(11, 16);
}

/** ISO zamanın saat dilimi farkı (dakika). "+03:00" → 180, "Z" → 0. */
function offsetMinutes(iso: string) {
  const m = /([+-])(\d{2}):(\d{2})$/.exec(iso);
  return m ? (m[1] === '-' ? -1 : 1) * (Number(m[2]) * 60 + Number(m[3])) : 0;
}

/** Bir anı (Date) rotanın yerel saatiyle "18:40" yazar. */
function clockAt(time: Date, offsetMin: number) {
  const local = new Date(time.getTime() + offsetMin * 60_000);
  return `${String(local.getUTCHours()).padStart(2, '0')}:${String(local.getUTCMinutes()).padStart(2, '0')}`;
}

export type DaylightNote = { tone: 'warn' | 'info'; text: string };

/** Gün batımına bundan az pay kalıyorsa hatırlatırız. */
const TIGHT_MARGIN_MIN = 45;

/**
 * "Şimdi başlarsam karanlık basmadan biter mi?" Tahmini süre rotanın tamamı içindir (A'dan B'ye).
 * Gün doğmadan önce ya da tahmin yoksa bir şey demiyoruz.
 */
export function daylightNote(now: Date, estimatedMinutes: number, today: DailyWeather | undefined): DaylightNote | null {
  if (!today?.sunset || !today.sunrise) return null;
  const sunrise = Date.parse(today.sunrise);
  const sunset = Date.parse(today.sunset);
  const offset = offsetMinutes(today.sunset);
  const sunsetClock = localClock(today.sunset);

  if (now.getTime() < sunrise) return null;
  if (now.getTime() >= sunset) {
    return { tone: 'warn', text: `🌙 Gün battı (${sunsetClock}). Karanlıkta yürüyeceksen fener al.` };
  }

  const finish = new Date(now.getTime() + estimatedMinutes * 60_000);
  const marginMin = (sunset - finish.getTime()) / 60_000;
  if (marginMin < 0) {
    return {
      tone: 'warn',
      text: `⚠️ Şimdi başlarsan tahmini bitiş ${clockAt(finish, offset)}, gün batımı ${sunsetClock}. Erken başla ya da rotayı kısalt.`,
    };
  }
  if (marginMin < TIGHT_MARGIN_MIN) {
    return { tone: 'info', text: `🌇 Gün batımı ${sunsetClock}: şimdi başlarsan ancak ${Math.round(marginMin)} dk payın kalıyor.` };
  }
  return { tone: 'info', text: `🌇 Gün batımı ${sunsetClock}` };
}
