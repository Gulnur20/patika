// Hava durumunu kartta göstermek için küçük yardımcılar. Hiçbir şey import etmiyor: Node ile test ediliyor.
// Metinler parametre (s): uygulama o anki dilin metinlerini (t.weather) verir, testler tr.weather'ı.

/** Bu dosyanın kullandığı metinler (src/i18n/tr.ts → weather). */
export type WeatherStrings = {
  unknown: string;
  clear: string;
  mostlyClear: string;
  partlyCloudy: string;
  overcast: string;
  fog: string;
  drizzle: string;
  rain: string;
  snow: string;
  showers: string;
  snowShowers: string;
  thunderstorm: string;
  today: string;
  tomorrow: string;
  weekdays: readonly string[];
  sunsetPassed: (sunset: string) => string;
  finishAfterSunset: (finish: string, sunset: string) => string;
  tightMargin: (sunset: string, minutes: number) => string;
  sunset: (sunset: string) => string;
};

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

/** WMO hava kodu → simge ve kısa ad. https://open-meteo.com/en/docs (WMO Weather interpretation codes) */
export function describeWeather(code: number | null, s: WeatherStrings): { emoji: string; text: string } {
  if (code === null) return { emoji: '❔', text: s.unknown };
  if (code === 0) return { emoji: '☀️', text: s.clear };
  if (code === 1) return { emoji: '🌤️', text: s.mostlyClear };
  if (code === 2) return { emoji: '⛅', text: s.partlyCloudy };
  if (code === 3) return { emoji: '☁️', text: s.overcast };
  if (code === 45 || code === 48) return { emoji: '🌫️', text: s.fog };
  if (code >= 51 && code <= 57) return { emoji: '🌦️', text: s.drizzle };
  if (code >= 61 && code <= 67) return { emoji: '🌧️', text: s.rain };
  if (code >= 71 && code <= 77) return { emoji: '🌨️', text: s.snow };
  if (code >= 80 && code <= 82) return { emoji: '🌦️', text: s.showers };
  if (code === 85 || code === 86) return { emoji: '🌨️', text: s.snowShowers };
  if (code >= 95) return { emoji: '⛈️', text: s.thunderstorm };
  return { emoji: '❔', text: s.unknown };
}

/** "Bugün", "Yarın" ya da "Cmt". index = tahmindeki sıra (0 = rotanın bugünü). */
export function dayLabel(date: string, index: number, s: WeatherStrings) {
  if (index === 0) return s.today;
  if (index === 1) return s.tomorrow;
  const [y, m, d] = date.split('-').map(Number);
  return s.weekdays[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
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
export function daylightNote(
  now: Date,
  estimatedMinutes: number,
  today: DailyWeather | undefined,
  s: WeatherStrings,
): DaylightNote | null {
  if (!today?.sunset || !today.sunrise) return null;
  const sunrise = Date.parse(today.sunrise);
  const sunset = Date.parse(today.sunset);
  const offset = offsetMinutes(today.sunset);
  const sunsetClock = localClock(today.sunset);

  if (now.getTime() < sunrise) return null;
  if (now.getTime() >= sunset) {
    return { tone: 'warn', text: s.sunsetPassed(sunsetClock) };
  }

  const finish = new Date(now.getTime() + estimatedMinutes * 60_000);
  const marginMin = (sunset - finish.getTime()) / 60_000;
  if (marginMin < 0) {
    return {
      tone: 'warn',
      text: s.finishAfterSunset(clockAt(finish, offset), sunsetClock),
    };
  }
  if (marginMin < TIGHT_MARGIN_MIN) {
    return { tone: 'info', text: s.tightMargin(sunsetClock, Math.round(marginMin)) };
  }
  return { tone: 'info', text: s.sunset(sunsetClock) };
}
