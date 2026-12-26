import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useMemo, useState } from 'react';
import { Alert, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';

import { PrimaryButton } from '@/components/FormField';
import { useAuth } from '@/features/auth/store';
import { cautiousMinutes } from '@/features/pace/personalTime';
import { usePaceFactor } from '@/features/pace/store';
import { atMinute, clockText, dateKey, dayOptions, dayText, reminderTime, sameDay, stepMinute } from '@/features/schedule/schedule';
import { schedule, usePlannedWalks } from '@/features/schedule/store';
import { daylightNote, describeWeather, type WeatherForecast } from '@/features/weather/weather';
import { api } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

/** Bir ay ilerisine kadar: daha uzağı için hava ve plan zaten belirsiz. */
const DAYS = 30;
const DEFAULT_MINUTE = 9 * 60;

const dayStrings = () => ({ ...t.weather, months: t.charts.months });

/** Rotayı yürüyeceğin günü ve saati seç; telefon bir gün önce akşam hatırlatır. */
export default function ScheduleScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { trailId, title, minutes } = useLocalSearchParams<{ trailId: string; title: string; minutes: string }>();
  const session = useAuth();
  const accountId = session.status === 'signedIn' ? session.user.id : null;
  const existing = usePlannedWalks(accountId).find((p) => p.trailId === trailId);
  const pace = usePaceFactor();
  const estimatedMinutes = Number(minutes) || 0;

  const [now] = useState(() => new Date());
  const days = useMemo(() => dayOptions(now, DAYS), [now]);
  // Seçim yapılmadıysa: kayıtlı plan, o da yoksa yarın 09:00.
  const [pickedDay, setPickedDay] = useState<Date | null>(null);
  const [pickedMinute, setPickedMinute] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [forecast, setForecast] = useState<WeatherForecast | null>(null);

  const planned = existing ? new Date(existing.startsAt) : null;
  const day = pickedDay ?? planned ?? days[1];
  const minute = pickedMinute ?? (planned ? planned.getHours() * 60 + planned.getMinutes() : DEFAULT_MINUTE);
  const startsAt = atMinute(day, minute);
  const past = startsAt <= now;

  useEffect(() => {
    let cancelled = false;
    api
      .getTrailWeather(trailId)
      .then((f) => !cancelled && setForecast(f))
      .catch(() => {}); // hava yoksa satır görünmez
    return () => {
      cancelled = true;
    };
  }, [trailId]);

  const weather = forecast?.days.find((d) => d.date === dateKey(startsAt));
  const sky = weather ? describeWeather(weather.weatherCode, t.weather) : null;
  const daylight = weather
    ? daylightNote(startsAt, cautiousMinutes(estimatedMinutes, pace), weather, {
        ...t.weather,
        finishAfterSunset: t.schedule.finishAfterSunset,
        tightMargin: t.schedule.tightMargin,
      })
    : null;
  const remindAt = reminderTime(startsAt, now);

  async function onSave() {
    setBusy(true);
    try {
      const result = await schedule.save(accountId, { id: trailId, title, estimatedMinutes }, startsAt);
      router.back();
      if (result.permissionDenied) Alert.alert(t.schedule.savedTitle, t.schedule.noPermission);
    } catch (e) {
      Alert.alert(t.schedule.saveFailed, e instanceof Error ? e.message : String(e));
      setBusy(false);
    }
  }

  async function onRemove() {
    await schedule.remove(accountId, trailId);
    router.back();
  }

  return (
    <ScrollView style={styles.container} contentContainerStyle={styles.content}>
      <Text style={styles.title}>{title}</Text>

      <View style={styles.section}>
        <View style={styles.labelRow}>
          <Text style={styles.label}>{t.schedule.day}</Text>
          {/* Seçili gün listede ekran dışında kalabilir: burada hep yazsın. */}
          <Text style={styles.chosen}>{dayText(day, now, dayStrings())}</Text>
        </View>
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.days}>
          {days.map((d) => {
            const selected = sameDay(d, day);
            return (
              <Pressable
                key={d.getTime()}
                onPress={() => setPickedDay(d)}
                style={[styles.day, selected && styles.dayActive]}
                accessibilityRole="radio"
                accessibilityState={{ checked: selected }}
              >
                <Text style={[styles.dayText, selected && styles.dayTextActive]}>{dayText(d, now, dayStrings())}</Text>
              </Pressable>
            );
          })}
        </ScrollView>
      </View>

      <View style={styles.section}>
        <Text style={styles.label}>{t.schedule.time}</Text>
        <View style={styles.timeRow}>
          <StepButton label="−" a11y={t.schedule.earlierA11y} onPress={() => setPickedMinute(stepMinute(minute, -1))} />
          <Text style={styles.time} accessibilityLiveRegion="polite">
            {clockText(startsAt)}
          </Text>
          <StepButton label="+" a11y={t.schedule.laterA11y} onPress={() => setPickedMinute(stepMinute(minute, 1))} />
        </View>
      </View>

      <View style={styles.info}>
        {weather && sky && (
          <Text style={styles.infoText}>
            {sky.emoji} {sky.text}
            {weather.minC != null && weather.maxC != null ? ` · ${Math.round(weather.minC)}–${Math.round(weather.maxC)}°` : ''}
            {weather.precipitationProbability != null && weather.precipitationProbability >= 20
              ? ` · ☔ ${t.weather.precipitation(weather.precipitationProbability)}`
              : ''}
          </Text>
        )}
        {daylight && <Text style={[styles.infoText, daylight.tone === 'warn' && styles.warn]}>{daylight.text}</Text>}
        {forecast && !weather && !past && <Text style={styles.muted}>{t.schedule.weatherLater}</Text>}
        <Text style={past ? styles.warn : styles.muted}>
          {past
            ? t.schedule.past
            : remindAt
              ? t.schedule.willRemind(dayText(remindAt, now, dayStrings()), clockText(remindAt))
              : t.schedule.tooSoon}
        </Text>
      </View>

      <PrimaryButton title={existing ? t.schedule.update : t.schedule.save} onPress={() => void onSave()} disabled={past} busy={busy} />
      {existing && (
        <Pressable onPress={() => void onRemove()} style={styles.remove} accessibilityRole="button">
          <Text style={styles.removeText}>{t.schedule.remove}</Text>
        </Pressable>
      )}
    </ScrollView>
  );
}

function StepButton({ label, a11y, onPress }: { label: string; a11y: string; onPress: () => void }) {
  return (
    <Pressable
      onPress={onPress}
      style={({ pressed }) => [styles.step, pressed && { opacity: 0.6 }]}
      accessibilityRole="button"
      accessibilityLabel={a11y}
    >
      <Text style={styles.stepText}>{label}</Text>
    </Pressable>
  );
}

const styles = themed(() =>
  StyleSheet.create({
    container: { flex: 1, backgroundColor: colors.background },
    content: { padding: 20, gap: 22, paddingBottom: 40 },
    title: { fontSize: 20, fontWeight: '700', color: colors.text },
    section: { gap: 10 },
    label: { fontSize: 15, fontWeight: '600', color: colors.muted },
    labelRow: { flexDirection: 'row', justifyContent: 'space-between' },
    chosen: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
    days: { gap: 8, paddingRight: 8 },
    day: {
      height: 44,
      paddingHorizontal: 16,
      borderRadius: 22,
      borderWidth: 1,
      borderColor: colors.border,
      backgroundColor: colors.card,
      alignItems: 'center',
      justifyContent: 'center',
    },
    dayActive: { backgroundColor: colors.primary, borderColor: colors.primary },
    dayText: { fontSize: 15, fontWeight: '600', color: colors.text },
    dayTextActive: { color: colors.onPrimary },
    timeRow: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 24 },
    time: { fontSize: 36, fontWeight: '800', color: colors.text, minWidth: 110, textAlign: 'center', fontVariant: ['tabular-nums'] },
    step: {
      width: 52,
      height: 52,
      borderRadius: 26,
      borderWidth: 1,
      borderColor: colors.border,
      backgroundColor: colors.card,
      alignItems: 'center',
      justifyContent: 'center',
    },
    stepText: { fontSize: 26, fontWeight: '600', color: colors.primaryDark },
    info: { gap: 6 },
    infoText: { fontSize: 15, color: colors.text, lineHeight: 21 },
    muted: { fontSize: 14, color: colors.muted, lineHeight: 20 },
    warn: { fontSize: 14, fontWeight: '700', color: colors.warning, lineHeight: 20 },
    remove: { alignSelf: 'center', padding: 8 },
    removeText: { fontSize: 15, fontWeight: '600', color: colors.danger },
  }),
);
