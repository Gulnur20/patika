import { StyleSheet, Text, View } from 'react-native';

import { SnapshotMarker } from '@/components/SnapshotMarker';
import { pointEmoji, type MapPoint } from '@/features/points/pointText';
import { formatDistance } from '@/lib/format';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

/**
 * Haritadaki su ve mola noktaları (💧 ⛺ 🏠 🧺 🔭). Dokununca adı ve rotaya uzaklığı küçük balonda çıkar.
 * look: tema anahtarı; işaretler dondurulduğu için tema değişince yeniden çizilsin.
 */
export function PointMarkers({ points, look }: { points: MapPoint[]; look: string }) {
  return points.map((p) => (
    <SnapshotMarker
      key={`${p.id}-${look}`}
      coordinate={{ latitude: p.latitude, longitude: p.longitude }}
      anchor={{ x: 0.5, y: 0.5 }}
      zIndex={4}
      title={p.name ?? pointLabel(p)}
      description={[p.name ? pointLabel(p) : null, t.points.fromTrail(formatDistance(p.distanceFromTrailMeters))]
        .filter(Boolean)
        .join(' · ')}
      onPress={(e) => e.stopPropagation()} // haritaya dokunulmuş sayılıp rota kapanmasın
    >
      <View style={styles.marker}>
        <Text style={styles.emoji}>{pointEmoji(p.kind)}</Text>
      </View>
    </SnapshotMarker>
  ));
}

/** Suyun içilebilir olduğu bilinmiyorsa bunu söyle. */
function pointLabel(p: MapPoint) {
  return p.kind === 'Water' && !p.isDrinkable ? t.points.unverifiedWater : t.points.kinds[p.kind];
}

const styles = themed(() => StyleSheet.create({
  marker: {
    width: 26,
    height: 26,
    borderRadius: 13,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: colors.card,
    borderWidth: 1,
    borderColor: colors.border,
  },
  emoji: { fontSize: 13 },
}));
