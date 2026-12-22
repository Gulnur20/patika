import { router } from 'expo-router';
import { ActivityIndicator, Alert, Pressable, ScrollView, Text, View } from 'react-native';

import { favorites, useFavoriteList } from '@/features/favorites/store';
import { myLists, useMyLists } from '@/features/lists/store';
import { offlineTrails, useOfflineTrails, type OfflineTrail } from '@/features/offline/store';
import { type TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatBytes, formatDistance } from '@/lib/format';
import { showTrailOnMap } from '@/lib/navigation';
import { t } from '@/lib/i18n';
import { colors } from '@/lib/theme';

import { styles } from './styles';

// Geçmiş ekranındaki yatay şeritler: planladığım rotalar, favoriler, listeler, telefondaki rotalar.

/** Haritada planladığım rotalar. Dokununca haritada açılır (oradan "Rotayı takip et"), basılı tutunca düzenle/sil. */
export function PlannedStrip({ trails, onLongPress }: { trails: TrailSummary[]; onLongPress: (trail: TrailSummary) => void }) {
  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>
        {t.plan.myPlans}
        {trails.length > 0 ? ` (${trails.length})` : ''}
      </Text>
      {trails.length === 0 ? (
        <Text style={styles.hint}>{t.plan.myPlansHint}</Text>
      ) : (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
          {trails.map((trail) => (
            <Pressable
              key={trail.id}
              onPress={() => showTrailOnMap(trail.id)}
              onLongPress={() => onLongPress(trail)}
              style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
              accessibilityLabel={t.history.showOnMapA11y(trail.title)}
            >
              <Text style={styles.favoriteTitle} numberOfLines={2}>
                📝 {trail.title}
              </Text>
              <Text style={styles.muted}>
                {formatDistance(trail.distanceMeters)}
                {trail.hasElevation ? ` · ↑${Math.round(trail.elevationGainMeters)} m` : ''}
              </Text>
            </Pressable>
          ))}
        </ScrollView>
      )}
    </View>
  );
}

/** Yıldızlanan rotalar, yatay kayan kartlar. Dokununca haritada açılır. Hiç favori yoksa nasıl ekleneceğini söyler. */
export function FavoritesStrip({ accountId }: { accountId: string | null }) {
  const list = useFavoriteList(accountId);
  if (!list) return null;

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>
        {t.history.favorites}
        {list.status === 'done' && list.total > 0 ? ` (${list.total})` : ''}
      </Text>
      {list.status === 'loading' && <ActivityIndicator style={styles.loading} color={colors.primary} />}
      {list.status === 'error' && (
        <Pressable onPress={() => void favorites.reloadList()}>
          <Text style={styles.errorText}>{list.message}</Text>
          <Text style={styles.retry}>{t.common.retry}</Text>
        </Pressable>
      )}
      {list.status === 'done' && list.trails.length === 0 && (
        <Text style={styles.hint}>{t.history.favoritesHint}</Text>
      )}
      {list.status === 'done' && list.trails.length > 0 && (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
          {list.trails.map((trail) => (
            <Pressable
              key={trail.id}
              onPress={() => showTrailOnMap(trail.id)}
              style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
              accessibilityLabel={t.history.showOnMapA11y(trail.title)}
            >
              <Text style={styles.favoriteTitle} numberOfLines={2}>
                ★ {trail.title}
              </Text>
              <Text style={styles.muted}>
                <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
                  {difficultyLabel[trail.difficulty]}
                </Text>
                {` · ${formatDistance(trail.distanceMeters)}`}
              </Text>
            </Pressable>
          ))}
        </ScrollView>
      )}
    </View>
  );
}

/** Kendi rota listelerim ("Yaz rotaları"). Dokununca liste açılır; sondaki kartla yeni liste. */
export function ListsStrip({ accountId }: { accountId: string | null }) {
  const state = useMyLists(accountId);
  if (!state) return null;

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>
        {t.lists.myLists}
        {state.status === 'done' && state.lists.length > 0 ? ` (${state.lists.length})` : ''}
      </Text>
      {state.status === 'loading' && <ActivityIndicator style={styles.loading} color={colors.primary} />}
      {state.status === 'error' && (
        <Pressable onPress={() => void myLists.reload()}>
          <Text style={styles.errorText}>{state.message}</Text>
          <Text style={styles.retry}>{t.common.retry}</Text>
        </Pressable>
      )}
      {state.status === 'done' && state.lists.length === 0 && <Text style={styles.hint}>{t.lists.hint}</Text>}
      {state.status === 'done' && (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
          {state.lists.map((list) => (
            <Pressable
              key={list.id}
              onPress={() => router.push({ pathname: '/list', params: { id: list.id } })}
              style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
            >
              <Text style={styles.favoriteTitle} numberOfLines={2}>
                📚 {list.title}
              </Text>
              <Text style={styles.muted}>
                {t.lists.trailCount(list.trailCount)}
                {list.isPublic ? '' : ' · 🔒'}
              </Text>
            </Pressable>
          ))}
          <Pressable
            onPress={() => router.push('/edit-list')}
            style={({ pressed }) => [styles.card, styles.favoriteCard, styles.newListCard, pressed && { opacity: 0.7 }]}
            accessibilityRole="button"
          >
            <Text style={styles.newListText}>＋ {t.lists.newList}</Text>
          </Pressable>
        </ScrollView>
      )}
    </View>
  );
}

/**
 * Telefona indirilmiş rotalar (internetsiz açılanlar). Dokununca haritada, basılı tutunca silinir.
 * Giriş yapmadan da görünür: indirmek için hesap gerekmiyor, dağda oturum da düşmüş olabilir.
 */
export function OfflineStrip({ hideWhenEmpty = false }: { hideWhenEmpty?: boolean }) {
  const { trails } = useOfflineTrails();
  if (hideWhenEmpty && trails.length === 0) return null;

  const total = trails.reduce((sum, trail) => sum + trail.bytes, 0);

  function confirmRemove(trail: OfflineTrail) {
    Alert.alert(
      t.offline.removeTitle,
      t.offline.removeBody(trail.title),
      [
        { text: t.common.cancel, style: 'cancel' },
        { text: t.common.delete, style: 'destructive', onPress: () => void offlineTrails.remove(trail.id) },
      ],
    );
  }

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>
        {t.offline.section}
        {trails.length > 0 ? ` (${trails.length} · ${formatBytes(total)})` : ''}
      </Text>
      {trails.length === 0 ? (
        <Text style={styles.hint}>{t.offline.hint}</Text>
      ) : (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
          {trails.map((trail) => (
            <Pressable
              key={trail.id}
              onPress={() => showTrailOnMap(trail.id)}
              onLongPress={() => confirmRemove(trail)}
              style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
              accessibilityLabel={t.offline.itemA11y(trail.title)}
            >
              <Text style={styles.favoriteTitle} numberOfLines={2}>
                📥 {trail.title}
              </Text>
              <Text style={styles.muted}>
                {formatDistance(trail.distanceMeters)} · {formatBytes(trail.bytes)}
              </Text>
              {trail.missingTiles > 0 && <Text style={styles.errorText}>{t.offline.mapIncomplete}</Text>}
            </Pressable>
          ))}
        </ScrollView>
      )}
    </View>
  );
}
