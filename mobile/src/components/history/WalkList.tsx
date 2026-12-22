import { useState } from 'react';
import { ActivityIndicator, Alert, Pressable, Text, View } from 'react-native';

import { importGpxFromDevice } from '@/features/trails/importGpx';
import { type TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance, formatElevation, formatMinutes } from '@/lib/format';
import { showTrailOnMap } from '@/lib/navigation';
import { locale, t } from '@/lib/i18n';
import { colors } from '@/lib/theme';

import { styles } from './styles';

// Geçmiş ekranındaki yürüyüş listesi: satırlar ve GPX ile yürüyüş ekleme.

/** Başka uygulamada (Wikiloc, Strava, Garmin...) kaydedilmiş bir yürüyüşün GPX dosyasını ekler. */
export function ImportGpxButton({ onImported }: { onImported: () => void }) {
  const [busy, setBusy] = useState(false);

  async function onPress() {
    setBusy(true);
    try {
      const trail = await importGpxFromDevice();
      if (!trail) return; // vazgeçildi
      onImported();
      Alert.alert(t.history.gpxAdded, `“${trail.title}” · ${formatDistance(trail.distanceMeters)}`, [
        { text: t.common.ok, style: 'cancel' },
        { text: t.common.showOnMap, onPress: () => showTrailOnMap(trail.id) },
      ]);
    } catch (e) {
      Alert.alert(t.history.gpxFailed, e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Pressable
      onPress={onPress}
      disabled={busy}
      style={[styles.card, styles.importButton]}
      accessibilityRole="button"
      accessibilityLabel={t.history.gpxButtonA11y}
    >
      {busy ? (
        <ActivityIndicator color={colors.primary} />
      ) : (
        <>
          <Text style={styles.importTitle}>{t.history.gpxButton}</Text>
          <Text style={styles.hint}>{t.history.gpxButtonHint}</Text>
        </>
      )}
    </Pressable>
  );
}

export function TrailRow({ trail, onPress, onLongPress }: { trail: TrailSummary; onPress: () => void; onLongPress: () => void }) {
  const date = new Date(trail.createdAt).toLocaleDateString(locale(), { day: 'numeric', month: 'long', year: 'numeric' });
  const duration =
    trail.durationSeconds != null ? formatMinutes(trail.durationSeconds / 60) : `~${formatMinutes(trail.estimatedMinutes)}`;
  return (
    <Pressable
      onPress={onPress}
      onLongPress={onLongPress}
      style={({ pressed }) => [styles.card, styles.row, pressed && { opacity: 0.85 }]}
    >
      <View style={styles.flex}>
        <Text style={styles.rowTitle} numberOfLines={1}>
          {trail.isPublic ? '' : '🔒 '}
          {trail.title}
        </Text>
        <Text style={styles.muted}>
          {date} ·{' '}
          <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
            {difficultyLabel[trail.difficulty]}
          </Text>
        </Text>
        <Text style={styles.rowStats}>
          {formatDistance(trail.distanceMeters)}
          {trail.hasElevation ? t.history.climb(formatElevation(trail)) : ''} · {duration}
        </Text>
      </View>
      <Text style={styles.chevron}>›</Text>
    </Pressable>
  );
}
