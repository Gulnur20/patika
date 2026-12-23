import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import { goalProgress } from '@/features/goals/goalProgress';
import { useGoal } from '@/features/goals/store';
import { formatDecimal, formatDistance } from '@/lib/format';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

/**
 * Bu ayın hedefi: ilerleme çubuğu ve tek satırlık durum ("Planın önündesin"). Hedef yoksa sade bir
 * "Aylık hedef koy" bağlantısı. Dokununca hedef ekranı açılır.
 */
export function GoalBar({ accountId, doneMeters }: { accountId: string; doneMeters: number }) {
  const goal = useGoal(accountId);
  const [now] = useState(() => new Date()); // ayın kaçında olduğumuz; ekran açıkken gün değişmesi önemsiz

  if (goal === undefined) return null; // telefondan okunuyor (bir an)

  if (goal === null) {
    return (
      <Pressable
        onPress={() => router.push('/goal')}
        style={styles.setButton}
        hitSlop={6}
        accessibilityRole="button"
        accessibilityLabel={t.goal.setA11y}
      >
        <Text style={styles.setText}>{t.goal.set}</Text>
      </Pressable>
    );
  }

  const p = goalProgress(goal, doneMeters, now);
  const status = p.reached
    ? t.goal.reached
    : `${t.goal.pace[p.pace]} · ${t.goal.perDay(formatDistance(p.perDayMeters))}`;

  return (
    <Pressable
      onPress={() => router.push('/goal')}
      style={({ pressed }) => [styles.box, pressed && { opacity: 0.8 }]}
      accessibilityRole="button"
      accessibilityLabel={`${t.goal.editA11y}. ${t.goal.percent(p.percent)}. ${status}`}
    >
      <View style={styles.row}>
        <Text style={styles.label}>{t.goal.label(formatGoal(goal))}</Text>
        <Text style={styles.percent}>{t.goal.percent(p.percent)}</Text>
      </View>
      <View style={styles.track}>
        <View style={[styles.fill, { width: `${Math.max(p.ratio * 100, 2)}%` }]} />
      </View>
      <Text style={[styles.status, p.reached && styles.reached]}>{status}</Text>
    </Pressable>
  );
}

/** 50000 → "50 km", 12500 → "12,5 km" (hedefte gereksiz sıfır olmasın). */
function formatGoal(meters: number) {
  const km = meters / 1000;
  return `${Number.isInteger(km) ? km : formatDecimal(km)} km`;
}

const styles = themed(() => StyleSheet.create({
  setButton: { alignSelf: 'flex-start', marginTop: 10 },
  setText: { fontSize: 15, fontWeight: '600', color: colors.primaryDark },
  box: { marginTop: 12, gap: 6 },
  row: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'baseline' },
  label: { fontSize: 14, fontWeight: '600', color: colors.text },
  percent: { fontSize: 14, fontWeight: '700', color: colors.primaryDark, fontVariant: ['tabular-nums'] },
  track: { height: 10, borderRadius: 5, backgroundColor: colors.border, overflow: 'hidden' },
  fill: { height: '100%', borderRadius: 5, backgroundColor: colors.primary },
  status: { fontSize: 13, color: colors.muted },
  reached: { color: colors.primaryDark, fontWeight: '700' },
}));
