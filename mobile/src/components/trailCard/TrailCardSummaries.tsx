import { router } from 'expo-router';
import { useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import { Stars } from '@/components/Stars';
import { conditionEmoji, groupConditions, isSerious, timeAgo } from '@/features/conditions/conditionText';
import { useConditions } from '@/features/conditions/store';
import { pointSummary, type MapPoint } from '@/features/points/pointText';
import { recordLines } from '@/features/records/recordText';
import { useReviews } from '@/features/reviews/store';
import { api, type TrailSummary } from '@/lib/api';
import { formatDecimal, formatMinutes } from '@/lib/format';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

// Rota kartındaki özet satırları: kişisel rekor, yol durumu ve yorumlar.

/** Kendi yürüyüşümse ve bu rotayı daha önce de yürüdüysem: "🏁 3. kez · ⚡ 6 dk hızlı · 🏆". İlk kezse yer kaplamaz. */
export function RecordLine({ trailId, durationSeconds }: { trailId: string; durationSeconds: number }) {
  const [lines, setLines] = useState<string[]>([]);

  useEffect(() => {
    let cancelled = false;
    api
      .getTrailRecord(trailId)
      .then((record) => !cancelled && setLines(recordLines(record, durationSeconds, t.personalRecord, formatMinutes)))
      .catch(() => {}); // internet yoksa göstermemek yeterli
    return () => {
      cancelled = true;
    };
  }, [trailId, durationSeconds]);

  if (lines.length === 0) return null;
  return (
    <Text style={styles.recordLine} numberOfLines={3}>
      {lines.join(' · ')}
    </Text>
  );
}

export function openConditions(trail: TrailSummary) {
  router.push({ pathname: '/conditions', params: { trailId: trail.id, title: trail.title } });
}

/**
 * Yol uyarıları: "⛔ Yol kapalı · 3 kişi · 2 gün önce" (en fazla 2 satır), yoksa "Durum bildir ›".
 * onlySerious: kısa kartta sadece ciddi uyarılar (yol kapalı, hasarlı); yoksa hiç yer kaplamaz.
 */
export function ConditionSummary({ trail, onlySerious = false }: { trail: TrailSummary; onlySerious?: boolean }) {
  const state = useConditions(trail.id);
  if (state?.status !== 'done') return null; // yüklenirken ya da internet yokken yer kaplamasın

  const all = groupConditions(state.items);
  const groups = onlySerious ? all.filter((g) => isSerious(g.type)) : all;
  if (onlySerious && groups.length === 0) return null;
  const shown = groups.slice(0, 2);
  const now = state.loadedAt;

  return (
    <Pressable
      style={({ pressed }) => [styles.conditions, pressed && { opacity: 0.6 }]}
      onPress={() => openConditions(trail)}
      hitSlop={6}
      accessibilityRole="button"
    >
      {shown.map((g) => (
        <Text
          key={g.type}
          style={[styles.conditionLine, isSerious(g.type) && styles.conditionLineSerious]}
          numberOfLines={2}
        >
          {conditionEmoji(g.type)} {t.conditions.types[g.type]}
          {g.count > 1 ? ` · ${t.conditions.reporters(g.count)}` : ''} · {timeAgo(g.latest.createdAt, now, t.conditions)}
          {g.latest.note ? ` · “${g.latest.note}”` : ''}
        </Text>
      ))}
      {!onlySerious && (
        <View style={styles.reviewRow}>
          <Text style={styles.reviewText}>{groups.length === 0 ? t.conditions.none : ''}</Text>
          <Text style={styles.reviewMore}>
            {groups.length > shown.length ? t.conditions.more(groups.length - shown.length) : t.conditions.open}
          </Text>
        </View>
      )}
    </Pressable>
  );
}

/** "💧 2 su · ⛺ 1 kamp yeri": rotanın çevresindekiler; haritada da işaretli. Yoksa yer kaplamaz. */
export function PointLine({ points }: { points: MapPoint[] }) {
  if (points.length === 0) return null;
  return (
    <View style={styles.points}>
      <Text style={styles.pointText}>{pointSummary(points, t.points.count)}</Text>
      {points.some((p) => p.kind === 'Water') && <Text style={styles.pointNote}>{t.points.waterNote}</Text>}
    </View>
  );
}

/** ★ 4,3 · 12 yorum ›: dokununca yorumlar ekranı (okuma, kendi yorumunu yazma). */
export function ReviewSummary({ trail, isMine }: { trail: TrailSummary; isMine: boolean }) {
  const state = useReviews(trail.id);
  if (state?.status !== 'done') return null; // yüklenirken ya da internet yokken yer kaplamasın

  return (
    <Pressable
      style={({ pressed }) => [styles.reviewRow, pressed && { opacity: 0.6 }]}
      onPress={() =>
        router.push({ pathname: '/reviews', params: { trailId: trail.id, title: trail.title, mine: isMine ? '1' : '0' } })
      }
      hitSlop={6}
      accessibilityRole="button"
    >
      {state.averageRating != null ? (
        <>
          <Stars value={state.averageRating} size={15} />
          <Text style={styles.reviewText}>
            {t.reviews.summary(formatDecimal(state.averageRating), state.reviewCount)}
          </Text>
        </>
      ) : (
        <Text style={styles.reviewText}>{isMine ? t.reviews.none : t.reviews.noneBeFirst}</Text>
      )}
      <Text style={styles.reviewMore}>{t.reviews.more}</Text>
    </Pressable>
  );
}

const styles = themed(() => StyleSheet.create({
  recordLine: { fontSize: 13, color: colors.text, marginTop: 6 },
  reviewRow: { flexDirection: 'row', alignItems: 'center', gap: 6, marginTop: 8 },
  reviewText: { flex: 1, fontSize: 14, color: colors.muted },
  reviewMore: { fontSize: 14, fontWeight: '700', color: colors.primaryDark },
  points: { marginTop: 10, gap: 2 },
  pointText: { fontSize: 14, color: colors.text },
  pointNote: { fontSize: 12, color: colors.muted },
  conditions: { marginTop: 4, gap: 4 },
  conditionLine: {
    fontSize: 14,
    fontWeight: '600',
    color: colors.warning,
    backgroundColor: colors.warningBackground,
    borderRadius: 8,
    paddingHorizontal: 8,
    paddingVertical: 5,
    overflow: 'hidden',
  },
  conditionLineSerious: { color: colors.danger, backgroundColor: colors.dangerBackground },
}));
