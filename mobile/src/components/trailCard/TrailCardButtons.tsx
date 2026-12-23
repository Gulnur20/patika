import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, Text } from 'react-native';

import { useAuth } from '@/features/auth/store';
import { favorites, useIsFavorite } from '@/features/favorites/store';
import { offlineTrails, useOfflineStatus, type OfflineTrail } from '@/features/offline/store';
import { shareTrailGpx } from '@/features/trails/shareGpx';
import type { TrailSummary } from '@/lib/api';
import { formatBytes } from '@/lib/format';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

// Rota kartının düğmeleri: favori, telefona indir, listeye ekle, paylaş (resim ya da GPX).

/** ☆ / ★: rotayı "sonra yürürüm" diye kaydeder. Giriş yapılmamışsa önce giriş ekranı. */
export function FavoriteButton({ trailId }: { trailId: string }) {
  const session = useAuth();
  const accountId = session.status === 'signedIn' ? session.user.id : null;
  const isFavorite = useIsFavorite(trailId, accountId);

  function onPress() {
    if (!accountId) {
      router.push('/login');
      return;
    }
    favorites.toggle(trailId).catch((e: Error) => Alert.alert(t.trail.favoriteFailed, e.message));
  }

  return (
    <Pressable
      onPress={onPress}
      disabled={accountId !== null && isFavorite === null} // durum sunucudan gelene kadar
      hitSlop={8}
      style={styles.favoriteButton}
      accessibilityRole="button"
      accessibilityState={{ selected: isFavorite === true }}
      accessibilityLabel={isFavorite ? t.trail.removeFavorite : t.trail.addFavorite}
    >
      <Text style={[styles.favoriteText, isFavorite && styles.favoriteTextActive]}>{isFavorite ? '★' : '☆'}</Text>
    </Pressable>
  );
}

/**
 * ⬇ İndir: rotayı ve çevresinin haritasını telefona kaydeder, dağda internetsiz de açılır.
 * İnerken yüzde gösterir; indirildiyse "✓ Telefonda" (dokununca boyutu, eksik kareleri tamamlama ve silme).
 */
export function OfflineButton({ trailId }: { trailId: string }) {
  const status = useOfflineStatus(trailId);

  function download() {
    offlineTrails
      .download(trailId)
      .then((saved) => {
        if (saved.missingTiles > 0) {
          Alert.alert(
            t.offline.partialTitle,
            t.offline.partialBody(saved.missingTiles),
          );
        }
      })
      .catch((e: Error) => Alert.alert(t.offline.failed, e.message));
  }

  function showSaved(saved: OfflineTrail) {
    const missing = saved.missingTiles > 0 ? `\n\n${t.offline.missingTiles(saved.missingTiles)}` : '';
    Alert.alert(
      t.offline.savedTitle,
      t.offline.savedBody(formatBytes(saved.bytes)) + missing,
      [
        { text: t.common.delete, style: 'destructive', onPress: () => void offlineTrails.remove(trailId) },
        ...(saved.missingTiles > 0 ? [{ text: t.offline.downloadMissing, onPress: download }] : []),
        { text: t.common.ok, style: 'cancel' as const },
      ],
    );
  }

  const label =
    status.kind === 'downloading'
      ? status.progress.total > 0
        ? t.weather.percent(Math.floor((status.progress.done / status.progress.total) * 100))
        : '…'
      : status.kind === 'saved'
        ? status.trail.missingTiles > 0
          ? t.offline.incomplete
          : t.offline.saved
        : t.offline.download;

  return (
    <Pressable
      style={({ pressed }) => [styles.offlineButton, pressed && { opacity: 0.7 }]}
      onPress={() => (status.kind === 'saved' ? showSaved(status.trail) : download())}
      disabled={status.kind === 'downloading'}
      accessibilityRole="button"
      accessibilityLabel={
        status.kind === 'saved' ? t.offline.savedA11y : t.offline.downloadA11y
      }
    >
      {status.kind === 'downloading' && <ActivityIndicator size="small" color={colors.primary} />}
      <Text style={styles.offlineText}>{label}</Text>
    </Pressable>
  );
}

/** ＋ Liste: rotayı kendi listelerimden birine ekler ("Yaz rotaları"). Giriş yapılmamışsa önce giriş ekranı. */
export function ListButton({ trail }: { trail: TrailSummary }) {
  const signedIn = useAuth().status === 'signedIn';
  return (
    <Pressable
      style={({ pressed }) => [styles.offlineButton, pressed && { opacity: 0.7 }]}
      onPress={() =>
        signedIn
          ? router.push({ pathname: '/add-to-list', params: { trailId: trail.id, title: trail.title } })
          : router.push('/login')
      }
      accessibilityRole="button"
      accessibilityLabel={t.lists.addA11y}
    >
      <Text style={styles.offlineText}>{t.lists.addButton}</Text>
    </Pressable>
  );
}

/**
 * Paylaş ↗: resim kartı (WhatsApp, Instagram) ya da GPX dosyası (başka yürüyüş uygulamaları, GPS cihazları).
 * İkisi tek düğmede, kartın üst satırı kalabalık olmasın.
 */
export function ShareButton({ trailId }: { trailId: string }) {
  const [busy, setBusy] = useState(false);

  function choose() {
    Alert.alert(t.share.chooseTitle, t.share.chooseBody, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.share.asGpx, onPress: () => void shareGpx() },
      { text: t.share.asImage, onPress: () => router.push({ pathname: '/share', params: { id: trailId } }) },
    ]);
  }

  async function shareGpx() {
    setBusy(true);
    try {
      await shareTrailGpx(trailId);
    } catch (e) {
      Alert.alert(t.trail.gpxFailed, e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Pressable
      onPress={choose}
      disabled={busy}
      hitSlop={8}
      style={styles.gpxButton}
      accessibilityRole="button"
      accessibilityLabel={t.trail.shareA11y}
    >
      {busy ? <ActivityIndicator size="small" color={colors.primary} /> : <Text style={styles.gpxText}>{t.trail.share}</Text>}
    </Pressable>
  );
}

const styles = themed(() => StyleSheet.create({
  offlineButton: {
    minWidth: 104,
    height: 40,
    borderRadius: 20,
    borderWidth: 1,
    borderColor: colors.primary,
    flexDirection: 'row',
    gap: 6,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 12,
  },
  offlineText: { color: colors.primaryDark, fontSize: 14, fontWeight: '700' },
  gpxButton: {
    minWidth: 64,
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 14,
    paddingHorizontal: 10,
    paddingVertical: 5,
    marginLeft: 8,
  },
  gpxText: { fontSize: 13, fontWeight: '700', color: colors.primaryDark },
  favoriteButton: { marginLeft: 8, paddingHorizontal: 4 },
  favoriteText: { fontSize: 24, lineHeight: 28, color: colors.muted },
  favoriteTextActive: { color: colors.warning },
}));
