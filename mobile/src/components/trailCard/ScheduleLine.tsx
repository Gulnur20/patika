import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, Text } from 'react-native';

import { useAuth } from '@/features/auth/store';
import { clockText, dayText } from '@/features/schedule/schedule';
import { usePlannedWalks } from '@/features/schedule/store';
import type { TrailSummary } from '@/lib/api';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

export function openSchedule(trail: Pick<TrailSummary, 'id' | 'title' | 'estimatedMinutes'>) {
  router.push({
    pathname: '/schedule',
    params: { trailId: trail.id, title: trail.title, minutes: String(trail.estimatedMinutes) },
  });
}

/**
 * "📅 Yarın 09:00 · Değiştir ›" ya da plan yoksa "📅 Bu yürüyüşü planla ›". onlyPlanned: kısa kartta sadece
 * plan varsa görünür.
 */
export function ScheduleLine({ trail, onlyPlanned = false }: { trail: TrailSummary; onlyPlanned?: boolean }) {
  const session = useAuth();
  const plan = usePlannedWalks(session.status === 'signedIn' ? session.user.id : null).find((p) => p.trailId === trail.id);
  const [now] = useState(() => new Date());
  if (onlyPlanned ? !plan : plan) return null; // plan varsa zaten kartın üst kısmında yazıyor

  const at = plan ? new Date(plan.startsAt) : null;
  return (
    <Pressable
      onPress={() => openSchedule(trail)}
      hitSlop={6}
      style={({ pressed }) => [styles.line, pressed && { opacity: 0.6 }]}
      accessibilityRole="button"
    >
      <Text style={styles.text}>
        {at
          ? t.schedule.planned(`${dayText(at, now, { ...t.weather, months: t.charts.months })} ${clockText(at)}`)
          : t.schedule.open}
      </Text>
    </Pressable>
  );
}

const styles = themed(() =>
  StyleSheet.create({
    line: { marginTop: 8, alignSelf: 'flex-start' },
    text: { fontSize: 14, fontWeight: '700', color: colors.primaryDark },
  }),
);
