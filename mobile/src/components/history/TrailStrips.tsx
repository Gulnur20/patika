import { router } from 'expo-router';
import { useState, type ReactNode } from 'react';
import { ActivityIndicator, Alert, Pressable, ScrollView, Text, View } from 'react-native';

import { Segmented } from '@/components/Segmented';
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

// Geçmiş ekranındaki "Kayıtlı rotalar": favoriler, listeler, planladıklarım ve telefondakiler.
// Dördü alt alta çok yer kaplıyordu; artık tek bölümde sekmeli, bir seferde biri görünür.

type Tab = 'favorites' | 'lists' | 'planned' | 'offline';

/** Son seçilen sekme: Geçmiş'e dönünce aynı sekme açık kalsın (uygulama açık olduğu sürece). */
let lastTab: Tab = 'favorites';

export function SavedTrails({
  accountId,
  planned,
  onLongPressPlanned,
}: {
  accountId: string;
  planned: TrailSummary[];
  onLongPressPlanned: (trail: TrailSummary) => void;
}) {
  const [tab, setTab] = useState<Tab>(lastTab);
  const tabs: { value: Tab; label: string }[] = [
    { value: 'favorites', label: t.history.tabs.favorites },
    { value: 'lists', label: t.history.tabs.lists },
    { value: 'planned', label: t.history.tabs.planned },
    { value: 'offline', label: t.history.tabs.offline },
  ];

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>{t.history.saved}</Text>
      <View style={styles.tabs}>
        <Segmented
          a11yLabel={t.history.saved}
          options={tabs}
          value={tab}
          onChange={(next) => {
            lastTab = next;
            setTab(next);
          }}
        />
      </View>
      {tab === 'favorites' && <FavoritesBody accountId={accountId} />}
      {tab === 'lists' && <ListsBody accountId={accountId} />}
      {tab === 'planned' && <PlannedBody trails={planned} onLongPress={onLongPressPlanned} />}
      {tab === 'offline' && <OfflineBody />}
    </View>
  );
}

/** Giriş yapmamışken sadece telefondaki rotalar (indirmek için hesap gerekmiyor). Boşsa hiç görünmez. */
export function OfflineSection() {
  const { trails } = useOfflineTrails();
  if (trails.length === 0) return null;
  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>{t.offline.section}</Text>
      <OfflineBody />
    </View>
  );
}

/** Yatay kayan küçük kart. */
function MiniCard({
  title,
  subtitle,
  warning,
  onPress,
  onLongPress,
  a11yLabel,
}: {
  title: string;
  subtitle: ReactNode;
  warning?: string;
  onPress: () => void;
  onLongPress?: () => void;
  a11yLabel?: string;
}) {
  return (
    <Pressable
      onPress={onPress}
      onLongPress={onLongPress}
      style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
      accessibilityRole="button"
      accessibilityLabel={a11yLabel}
    >
      <Text style={styles.favoriteTitle} numberOfLines={2}>
        {title}
      </Text>
      <Text style={styles.muted}>{subtitle}</Text>
      {warning && <Text style={styles.errorText}>{warning}</Text>}
    </Pressable>
  );
}

function Row({ children }: { children: ReactNode }) {
  return (
    <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
      {children}
    </ScrollView>
  );
}

function Failed({ message, onRetry }: { message: string; onRetry: () => void }) {
  return (
    <Pressable onPress={onRetry} style={styles.tabBody}>
      <Text style={styles.errorText}>{message}</Text>
      <Text style={styles.retry}>{t.common.retry}</Text>
    </Pressable>
  );
}

/** Yıldızlanan rotalar. Dokununca haritada açılır. */
function FavoritesBody({ accountId }: { accountId: string }) {
  const list = useFavoriteList(accountId);
  if (!list || list.status === 'loading') return <ActivityIndicator style={styles.tabBody} color={colors.primary} />;
  if (list.status === 'error') return <Failed message={list.message} onRetry={() => void favorites.reloadList()} />;
  if (list.trails.length === 0) return <Text style={[styles.hint, styles.tabBody]}>{t.history.favoritesHint}</Text>;
  return (
    <Row>
      {list.trails.map((trail) => (
        <MiniCard
          key={trail.id}
          title={trail.title}
          subtitle={
            <>
              <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>
                {difficultyLabel[trail.difficulty]}
              </Text>
              {` · ${formatDistance(trail.distanceMeters)}`}
            </>
          }
          onPress={() => showTrailOnMap(trail.id)}
          a11yLabel={t.history.showOnMapA11y(trail.title)}
        />
      ))}
    </Row>
  );
}

/** Kendi rota listelerim ("Yaz rotaları"). Dokununca liste açılır; sondaki kartla yeni liste. */
function ListsBody({ accountId }: { accountId: string }) {
  const state = useMyLists(accountId);
  if (!state || state.status === 'loading') return <ActivityIndicator style={styles.tabBody} color={colors.primary} />;
  if (state.status === 'error') return <Failed message={state.message} onRetry={() => void myLists.reload()} />;
  return (
    <>
      {state.lists.length === 0 && <Text style={[styles.hint, styles.tabBody]}>{t.lists.hint}</Text>}
      <Row>
        {state.lists.map((list) => (
          <MiniCard
            key={list.id}
            title={list.title}
            subtitle={`${t.lists.trailCount(list.trailCount)}${list.isPublic ? '' : ' · 🔒'}`}
            onPress={() => router.push({ pathname: '/list', params: { id: list.id } })}
          />
        ))}
        <Pressable
          onPress={() => router.push('/edit-list')}
          style={({ pressed }) => [styles.card, styles.favoriteCard, styles.newListCard, pressed && { opacity: 0.7 }]}
          accessibilityRole="button"
        >
          <Text style={styles.newListText}>＋ {t.lists.newList}</Text>
        </Pressable>
      </Row>
    </>
  );
}

/** Haritada planladığım rotalar. Dokununca haritada açılır (oradan "Rotayı takip et"), basılı tutunca düzenle/sil. */
function PlannedBody({ trails, onLongPress }: { trails: TrailSummary[]; onLongPress: (trail: TrailSummary) => void }) {
  if (trails.length === 0) return <Text style={[styles.hint, styles.tabBody]}>{t.plan.myPlansHint}</Text>;
  return (
    <Row>
      {trails.map((trail) => (
        <MiniCard
          key={trail.id}
          title={trail.title}
          subtitle={`${formatDistance(trail.distanceMeters)}${trail.hasElevation ? ` · ↑${Math.round(trail.elevationGainMeters)} m` : ''}`}
          onPress={() => showTrailOnMap(trail.id)}
          onLongPress={() => onLongPress(trail)}
          a11yLabel={t.history.showOnMapA11y(trail.title)}
        />
      ))}
    </Row>
  );
}

/** Telefona indirilmiş rotalar (internetsiz açılanlar). Dokununca haritada, basılı tutunca silinir. */
function OfflineBody() {
  const { trails } = useOfflineTrails();
  if (trails.length === 0) return <Text style={[styles.hint, styles.tabBody]}>{t.offline.hint}</Text>;

  const total = trails.reduce((sum, trail) => sum + trail.bytes, 0);

  function confirmRemove(trail: OfflineTrail) {
    Alert.alert(t.offline.removeTitle, t.offline.removeBody(trail.title), [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.common.delete, style: 'destructive', onPress: () => void offlineTrails.remove(trail.id) },
    ]);
  }

  return (
    <>
      <Text style={[styles.hint, styles.tabBody]}>
        {trails.length} · {formatBytes(total)}
      </Text>
      <Row>
        {trails.map((trail) => (
          <MiniCard
            key={trail.id}
            title={trail.title}
            subtitle={`${formatDistance(trail.distanceMeters)} · ${formatBytes(trail.bytes)}`}
            warning={trail.missingTiles > 0 ? t.offline.mapIncomplete : undefined}
            onPress={() => showTrailOnMap(trail.id)}
            onLongPress={() => confirmRemove(trail)}
            a11yLabel={t.offline.itemA11y(trail.title)}
          />
        ))}
      </Row>
    </>
  );
}
