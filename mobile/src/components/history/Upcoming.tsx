import { router, useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import { ProgressBar } from '@/components/ProgressBar';
import { openSchedule } from '@/components/trailCard/ScheduleLine';
import { progressRatio, sortByProgress, type LongTrail } from '@/features/longTrails/progress';
import { clockText, dayText, upcoming } from '@/features/schedule/schedule';
import { usePlannedWalks } from '@/features/schedule/store';
import { api } from '@/lib/api';
import { t } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';

import { styles } from './styles';

// Geçmiş ekranında önümde ne var: planladığım yürüyüşler ve başladığım uzun parkurlar. Yoksa yer kaplamazlar.

/** "Sıradaki yürüyüşler": dokununca haritada, "Değiştir" ile gün/saat ekranı. */
export function UpcomingWalks({ accountId }: { accountId: string | null }) {
  const plans = usePlannedWalks(accountId);
  const [now, setNow] = useState(() => new Date());
  useFocusEffect(useCallback(() => setNow(new Date()), [])); // günler geçtikçe "Yarın" → "Bugün"
  const next = upcoming(plans, now);
  if (next.length === 0) return null;

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>{t.schedule.upcoming}</Text>
      {next.map((plan) => {
        const at = new Date(plan.startsAt);
        return (
          <View key={plan.trailId} style={[styles.card, styles.upcoming]}>
            <Pressable
              onPress={() => showTrailOnMap(plan.trailId)}
              style={({ pressed }) => [styles.flex, pressed && { opacity: 0.6 }]}
              accessibilityRole="button"
              accessibilityLabel={t.history.showOnMapA11y(plan.title)}
            >
              <Text style={styles.rowTitle} numberOfLines={2}>
                {plan.title}
              </Text>
              <Text style={styles.muted}>
                📅 {dayText(at, now, { ...t.weather, months: t.charts.months })} {clockText(at)}
                {plan.reminderId ? ' · 🔔' : ''}
              </Text>
            </Pressable>
            <Pressable
              onPress={() => openSchedule({ id: plan.trailId, title: plan.title, estimatedMinutes: plan.estimatedMinutes })}
              hitSlop={10}
              accessibilityRole="button"
            >
              <Text style={styles.linkText}>{t.schedule.change}</Text>
            </Pressable>
          </View>
        );
      })}
    </View>
  );
}

const MAX_SHOWN = 3;

/** Başladığım uzun parkurlar ve ilerlemem. */
export function StartedLongTrails() {
  const [started, setStarted] = useState<LongTrail[]>([]);
  useFocusEffect(
    useCallback(() => {
      let cancelled = false;
      api
        .listLongTrails()
        .then((all) => !cancelled && setStarted(sortByProgress(all).filter((x) => x.walkedStageCount > 0)))
        .catch(() => {}); // internet yoksa göstermemek yeterli
      return () => {
        cancelled = true;
      };
    }, []),
  );
  if (started.length === 0) return null;

  return (
    <View style={styles.sectionHeader}>
      <View style={styles.sectionRow}>
        <Text style={styles.sectionTitle}>{t.longTrails.mine}</Text>
        <Pressable onPress={() => router.push('/long-trails')} hitSlop={8} accessibilityRole="button">
          <Text style={styles.linkText}>{t.longTrails.all}</Text>
        </Pressable>
      </View>
      {started.slice(0, MAX_SHOWN).map((trail) => (
        <Pressable
          key={trail.key}
          onPress={() => router.push({ pathname: '/long-trail', params: { key: trail.key } })}
          style={({ pressed }) => [styles.card, styles.longTrail, pressed && { opacity: 0.7 }]}
          accessibilityRole="button"
        >
          <Text style={styles.rowTitle}>{trail.name}</Text>
          <ProgressBar ratio={progressRatio(trail)} />
          <Text style={styles.muted}>{t.longTrails.progress(trail.walkedStageCount, trail.stageCount)}</Text>
        </Pressable>
      ))}
    </View>
  );
}
