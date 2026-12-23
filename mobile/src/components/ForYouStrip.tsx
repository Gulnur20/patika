import * as Location from 'expo-location';
import { useEffect, useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';

import { api, type Recommendations } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance } from '@/lib/format';
import { t } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';
import { colors, shadow, themed } from '@/lib/theme';

/**
 * Bilinen konum: izin zaten verildiyse telefonun son bildiği yer. İzin burada istenmez (harita ekranı ister);
 * konum yoksa sunucu son yürüyüşün başladığı yere göre önerir.
 */
async function lastKnownCoords() {
  try {
    const { status } = await Location.getForegroundPermissionsAsync();
    if (status !== 'granted') return undefined;
    const last = await Location.getLastKnownPositionAsync();
    return last ? { latitude: last.coords.latitude, longitude: last.coords.longitude } : undefined;
  } catch {
    return undefined;
  }
}

/**
 * "Senin için": son yürüyüşlerine benzer uzunlukta (biraz daha uzun), yakında ve beğenilen rotalar.
 * Öneri yoksa (yakında rota yok, konum ve yürüyüş de yok) hiç yer kaplamaz.
 */
export function ForYouStrip({ accountId }: { accountId: string }) {
  const [result, setResult] = useState<Recommendations | null>(null);

  useEffect(() => {
    let cancelled = false;
    lastKnownCoords()
      .then((coords) => api.recommendTrails(coords))
      .then((r) => !cancelled && setResult(r))
      .catch(() => {}); // öneri gelmezse şerit görünmez; asıl liste etkilenmesin
    return () => {
      cancelled = true;
    };
  }, [accountId]);

  if (!result || result.items.length === 0) return null;

  return (
    <View style={styles.section}>
      <Text style={styles.title}>{t.recommendations.title}</Text>
      <Text style={styles.hint}>{result.personalized ? t.recommendations.hint : t.recommendations.hintNearby}</Text>
      <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.row}>
        {result.items.map(({ trail, reasons, averageRating, reviewCount }) => (
          <Pressable
            key={trail.id}
            onPress={() => showTrailOnMap(trail.id)}
            style={({ pressed }) => [styles.card, pressed && { opacity: 0.7 }]}
            accessibilityRole="button"
            accessibilityLabel={t.history.showOnMapA11y(trail.title)}
          >
            <Text style={styles.cardTitle} numberOfLines={2}>
              {trail.title}
            </Text>
            <Text style={styles.muted}>
              <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
                {difficultyLabel[trail.difficulty]}
              </Text>
              {` · ${formatDistance(trail.distanceMeters)}`}
              {averageRating != null && reviewCount > 0 ? ` · ★ ${averageRating.toFixed(1)}` : ''}
            </Text>
            {reasons.length > 0 && (
              <Text style={styles.reason} numberOfLines={2}>
                {reasons.map((r) => t.recommendations.reasons[r]).join(' · ')}
              </Text>
            )}
            {trail.distanceFromYouMeters != null && (
              <Text style={styles.muted}>{t.trail.away(formatDistance(trail.distanceFromYouMeters))}</Text>
            )}
          </Pressable>
        ))}
      </ScrollView>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  section: { marginHorizontal: 16, marginTop: 20 },
  title: { fontSize: 17, fontWeight: '700', color: colors.text },
  hint: { fontSize: 12, color: colors.muted, marginTop: 2 },
  row: { gap: 10, paddingVertical: 6, paddingRight: 4 },
  card: { width: 190, padding: 12, gap: 4, borderRadius: 16, backgroundColor: colors.card, ...shadow(2) },
  cardTitle: { fontSize: 15, fontWeight: '700', color: colors.text },
  muted: { fontSize: 13, color: colors.muted },
  reason: { fontSize: 13, fontWeight: '600', color: colors.primaryDark },
}));
