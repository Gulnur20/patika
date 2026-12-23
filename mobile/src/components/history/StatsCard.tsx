import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import { MonthlyBars } from '@/components/MonthlyBars';
import { type TrailStats } from '@/lib/api';
import { formatDistance, formatMinutes } from '@/lib/format';
import { t } from '@/lib/i18n';

import { GoalBar } from './GoalBar';
import { styles } from './styles';

// Aylık özet ve grafik.

/** "Bu ay 12,4 km yürüdün" + aylık hedef + son 6 ay grafiği + tüm zamanlar. */
export function StatsCard({ stats, accountId }: { stats: TrailStats; accountId: string }) {
  const { thisMonth, allTime, longest } = stats;
  const [year] = useState(() => new Date().getFullYear());
  return (
    <View style={styles.card}>
      <Text style={styles.muted}>{t.history.thisMonth}</Text>
      <Text style={styles.hero}>
        {thisMonth.trailCount > 0 ? t.history.walkedDistance(formatDistance(thisMonth.distanceMeters)) : t.history.notYet}
      </Text>
      {thisMonth.trailCount > 0 && (
        <Text style={styles.muted}>
          {t.history.monthSummary(thisMonth.trailCount, Math.round(thisMonth.elevationGainMeters))}
          {thisMonth.durationSeconds > 0 ? ` · ${formatMinutes(thisMonth.durationSeconds / 60)}` : ''}
        </Text>
      )}
      <GoalBar accountId={accountId} doneMeters={thisMonth.distanceMeters} />

      <View style={styles.chart}>
        <MonthlyBars months={stats.lastMonths} />
      </View>

      <View style={styles.totals}>
        <Total label={t.history.totalWalks} value={String(allTime.trailCount)} />
        <Total label={t.history.totalDistance} value={formatDistance(allTime.distanceMeters)} />
        <Total label={t.history.totalClimb} value={`${Math.round(allTime.elevationGainMeters)} m`} />
      </View>
      {longest && (
        <Text style={[styles.muted, styles.longest]} numberOfLines={1}>
          {t.history.longest(longest.title, formatDistance(longest.distanceMeters))}
        </Text>
      )}
      {allTime.trailCount > 0 && (
        <View style={styles.cardButtons}>
          <Pressable onPress={() => router.push('/year')} style={styles.heatmapButton} accessibilityRole="button">
            <Text style={styles.heatmapText} numberOfLines={1}>{t.yearReview.open(year)}</Text>
          </Pressable>
          <Pressable onPress={() => router.push('/heatmap')} style={styles.heatmapButton} accessibilityRole="button">
            <Text style={styles.heatmapText} numberOfLines={1}>{t.heatmap.open}</Text>
          </Pressable>
        </View>
      )}
    </View>
  );
}

export function Total({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.total}>
      <Text style={styles.totalValue}>{value}</Text>
      <Text style={styles.totalLabel}>{label}</Text>
    </View>
  );
}
