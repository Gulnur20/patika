import { useEffect, useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';

import { dayLabel, daylightNote, describeWeather, type WeatherForecast } from '@/features/weather/weather';
import { api } from '@/lib/api';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

/** Kart her açıldığında aynı rotanın havası tekrar sorulmasın (sunucu da 30 dk saklıyor). */
const cache = new Map<string, { at: number; forecast: WeatherForecast }>();
const CACHE_MS = 10 * 60_000;

/**
 * Rota kartında hava: şimdi, sonraki iki gün ve gün batımı uyarısı. Hava servisine ulaşılamazsa
 * hiç görünmez (süs; rotanın kendisi daha önemli).
 */
export function TrailWeather({ trailId, estimatedMinutes }: { trailId: string; estimatedMinutes: number }) {
  const [forecast, setForecast] = useState<WeatherForecast | null>(() => fresh(trailId));

  useEffect(() => {
    if (fresh(trailId)) return;
    let cancelled = false;
    api
      .getTrailWeather(trailId)
      .then((f) => {
        cache.set(trailId, { at: Date.now(), forecast: f });
        if (!cancelled) setForecast(f);
      })
      .catch(() => {}); // hava yoksa satır görünmez
    return () => {
      cancelled = true;
    };
  }, [trailId]);

  if (!forecast) return null;
  const now = forecast.current;
  const nowWeather = now ? describeWeather(now.weatherCode, t.weather) : null;
  const note = daylightNote(new Date(), estimatedMinutes, forecast.days[0], t.weather);

  return (
    <View style={styles.box} accessible accessibilityLabel={accessibilityText(forecast)}>
      <View style={styles.row}>
        {now && nowWeather && (
          <Text style={styles.now}>
            {nowWeather.emoji} {Math.round(now.temperatureC)}° {nowWeather.text}
          </Text>
        )}
        {forecast.days.slice(1, 3).map((d, i) => (
          <Text key={d.date} style={styles.day}>
            {dayLabel(d.date, i + 1, t.weather)} {describeWeather(d.weatherCode, t.weather).emoji} {range(d.minC, d.maxC)}
            {d.precipitationProbability != null && d.precipitationProbability >= 20 ? ` · ${t.weather.precipitation(d.precipitationProbability)}` : ''}
          </Text>
        ))}
      </View>
      {note && <Text style={[styles.note, note.tone === 'warn' && styles.warn]}>{note.text}</Text>}
      <Text style={styles.source}>{t.weather.source}</Text>
    </View>
  );
}

function fresh(trailId: string) {
  const hit = cache.get(trailId);
  return hit && Date.now() - hit.at < CACHE_MS ? hit.forecast : null;
}

function range(min: number | null, max: number | null) {
  if (min == null || max == null) return '';
  return `${Math.round(min)}–${Math.round(max)}°`;
}

function accessibilityText(f: WeatherForecast) {
  const now = f.current
    ? t.weather.nowA11y(Math.round(f.current.temperatureC), describeWeather(f.current.weatherCode, t.weather).text)
    : '';
  const days = f.days
    .slice(1, 3)
    .map((d, i) => `${dayLabel(d.date, i + 1, t.weather)} ${describeWeather(d.weatherCode, t.weather).text}, ${range(d.minC, d.maxC)}`)
    .join('. ');
  return `${t.weather.a11yPrefix}${now}${days}`;
}

const styles = themed(() => StyleSheet.create({
  box: { marginTop: 10, gap: 4 },
  row: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', columnGap: 12, rowGap: 2 },
  now: { fontSize: 15, fontWeight: '700', color: colors.text },
  day: { fontSize: 13, color: colors.muted },
  note: { fontSize: 13, color: colors.text },
  warn: { color: colors.warning, fontWeight: '700' },
  source: { fontSize: 10, color: colors.muted },
}));
