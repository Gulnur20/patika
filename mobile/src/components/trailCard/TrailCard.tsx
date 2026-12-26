import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, useWindowDimensions, View } from 'react-native';

import { ElevationChart } from '@/components/ElevationChart';
import { MAP_ATTRIBUTION_HEIGHT } from '@/components/OsmMap';
import { PhotoStrip } from '@/components/PhotoStrip';
import { TrailWeather } from '@/components/TrailWeather';
import { cautiousMinutes, personalMinutes } from '@/features/pace/personalTime';
import { usePaceFactor } from '@/features/pace/store';
import type { PhotosState } from '@/features/photos/store';
import type { MapPoint } from '@/features/points/pointText';
import type { ElevationProfile, ProfilePoint } from '@/features/trails/elevationProfile';
import type { TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance, formatElevation, formatMinutes } from '@/lib/format';
import { t } from '@/lib/i18n';
import { openProfile } from '@/lib/navigation';
import { colors, shadow, themed } from '@/lib/theme';

import { ScheduleLine } from './ScheduleLine';
import { FavoriteButton, ListButton, OfflineButton, ShareButton } from './TrailCardButtons';
import { ConditionSummary, PointLine, RecordLine, ReviewSummary } from './TrailCardSummaries';

/**
 * Haritada seçilen rotanın kartı. Kısa açılır: ad, ölçüler, ciddi yol uyarısı ve düğmeler; haritayı kapatmasın.
 * "Ayrıntılar" ile kart içinde kayan bölüm açılır: rekor, yorumlar, yol durumu, hava, yükseklik grafiği,
 * fotoğraflar. Parçaları TrailCardButtons ve TrailCardSummaries'te.
 */
export function TrailCard({
  trail,
  profile,
  photos,
  points,
  isMine,
  signedIn,
  onOpenPhoto,
  onScrub,
  onClose,
}: {
  trail: TrailSummary;
  profile: ElevationProfile | null;
  photos: PhotosState | null;
  /** Rota çevresindeki su ve mola noktaları. */
  points: MapPoint[];
  isMine: boolean;
  /** Giriş yapılmışsa rotaya fotoğraf eklenebilir (kendi rotası olmasa da). */
  signedIn: boolean;
  onOpenPhoto: (index: number) => void;
  onScrub: (point: ProfilePoint | null) => void;
  onClose: () => void;
}) {
  const [expanded, setExpanded] = useState(false);
  const { height } = useWindowDimensions();
  const pace = usePaceFactor();
  // Yokuşu bilinmeyen rotada tahmin zaten eksik: kişisel süre gibi göstermeyelim.
  const personal = trail.hasElevation ? personalMinutes(trail.estimatedMinutes, pace) : null;

  return (
    <View style={styles.trailCard}>
      <View style={styles.row}>
        <Text style={styles.trailTitle} numberOfLines={2}>
          {trail.title}
        </Text>
        <FavoriteButton trailId={trail.id} />
        <ShareButton trailId={trail.id} />
        <Pressable onPress={onClose} hitSlop={12}>
          <Text style={styles.close}>✕</Text>
        </Pressable>
      </View>
      <Text style={styles.subtitle}>
        <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
          {difficultyLabel[trail.difficulty]}
        </Text>
        {trail.ownerUserName ? ' · ' : ''}
        {trail.ownerUserName ? (
          <Text
            style={styles.ownerLink}
            onPress={() => openProfile(trail.ownerUserName!)}
            accessibilityRole="link"
            accessibilityLabel={t.profile.openA11y(trail.ownerUserName)}
          >
            {trail.ownerUserName}
          </Text>
        ) : null}
        {trail.isPublic ? '' : ` · 🔒 ${t.common.private}`}
        {trail.distanceFromYouMeters != null ? ` · ${t.trail.away(formatDistance(trail.distanceFromYouMeters))}` : ''}
      </Text>
      {trail.isPlanned && <Text style={styles.plannedBadge}>📝 {t.plan.badge}</Text>}
      <View style={styles.stats}>
        <Stat label={t.trail.length} value={formatDistance(trail.distanceMeters)} />
        <Stat label={t.trail.climb} value={formatElevation(trail)} />
        {/* Yeterli yürüyüşü varsa kendi hızına göre. İrtifa bilinmiyorsa tahmin sadece mesafeden. */}
        <Stat
          label={personal != null ? t.trail.personalTime : trail.hasElevation ? t.trail.estimatedTime : t.trail.timeWithoutClimb}
          value={formatMinutes(personal ?? trail.estimatedMinutes)}
        />
      </View>
      <ConditionSummary trail={trail} onlySerious />
      <ScheduleLine trail={trail} onlyPlanned />
      <View style={styles.actions}>
        <Pressable
          style={({ pressed }) => [styles.followButton, pressed && { opacity: 0.85 }]}
          onPress={() => router.push({ pathname: '/follow', params: { trailId: trail.id } })}
          accessibilityRole="button"
        >
          <Text style={styles.followText}>{t.trail.walkThis}</Text>
        </Pressable>
        <OfflineButton trailId={trail.id} />
        <ListButton trail={trail} />
      </View>

      <Pressable
        onPress={() => setExpanded((v) => !v)}
        style={styles.toggle}
        hitSlop={6}
        accessibilityRole="button"
        accessibilityState={{ expanded }}
      >
        <Text style={styles.toggleText}>{expanded ? t.trail.less : t.trail.details}</Text>
      </Pressable>

      {expanded && (
        // Ekranın en fazla ~%40'ı: harita ve rota çizgisi görünür kalsın.
        <ScrollView style={{ maxHeight: height * 0.4 }} nestedScrollEnabled showsVerticalScrollIndicator={false}>
          {isMine && !trail.isPlanned && trail.durationSeconds != null && (
            <RecordLine trailId={trail.id} durationSeconds={trail.durationSeconds} />
          )}
          <ScheduleLine trail={trail} />
          <ReviewSummary trail={trail} isMine={isMine} />
          <ConditionSummary trail={trail} />
          <PointLine points={points} />
          <TrailWeather trailId={trail.id} estimatedMinutes={cautiousMinutes(trail.estimatedMinutes, pace)} />
          {profile && (
            <View style={styles.profile}>
              <ElevationChart profile={profile} onScrub={onScrub} />
            </View>
          )}
          <PhotoStrip trailId={trail.id} state={photos} canAdd={signedIn} onOpen={onOpenPhoto} />
        </ScrollView>
      )}
    </View>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.stat}>
      <Text style={styles.statValue}>{value}</Text>
      <Text style={styles.statLabel}>{label}</Text>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center' },
  subtitle: { fontSize: 14, color: colors.muted, marginTop: 4 },
  ownerLink: { color: colors.primaryDark, fontWeight: '600' },
  plannedBadge: { fontSize: 13, color: colors.muted, marginTop: 4 },
  trailCard: {
    position: 'absolute',
    left: 12,
    right: 12,
    bottom: MAP_ATTRIBUTION_HEIGHT + 4, // haritanın kaynak yazısı altta görünür kalsın
    backgroundColor: colors.card,
    borderRadius: 16,
    padding: 16,
    gap: 6,
    ...shadow(6),
  },
  trailTitle: { flex: 1, fontSize: 18, fontWeight: '700', color: colors.text },
  close: { fontSize: 18, color: colors.muted, paddingLeft: 12 },
  stats: { flexDirection: 'row', marginTop: 8 },
  stat: { flex: 1, alignItems: 'center' },
  statValue: { fontSize: 18, fontWeight: '700', color: colors.text },
  statLabel: { fontSize: 12, color: colors.muted, marginTop: 2 },
  profile: { marginTop: 10 },
  actions: { flexDirection: 'row', gap: 8, marginTop: 10 },
  followButton: {
    flex: 1,
    height: 40,
    borderRadius: 20,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  followText: { color: '#fff', fontSize: 15, fontWeight: '700' },
  toggle: { alignSelf: 'center', paddingVertical: 4, paddingHorizontal: 12 },
  toggleText: { fontSize: 14, fontWeight: '600', color: colors.primaryDark },
}));
