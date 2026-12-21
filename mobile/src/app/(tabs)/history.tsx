import { router, useFocusEffect } from 'expo-router';
import { useCallback, useRef, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  FlatList,
  Linking,
  Pressable,
  RefreshControl,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';

import { ComingSoon } from '@/components/ComingSoon';
import { ForYouStrip } from '@/components/ForYouStrip';
import { MonthlyBars } from '@/components/MonthlyBars';
import { auth, useAuth } from '@/features/auth/store';
import { inbox, useInbox } from '@/features/notifications/store';
import { favorites, useFavoriteList } from '@/features/favorites/store';
import { myLists, useMyLists } from '@/features/lists/store';
import { useMyHistory } from '@/features/history/useMyHistory';
import { offlineTrails, useOfflineTrails, type OfflineTrail } from '@/features/offline/store';
import { importGpxFromDevice } from '@/features/trails/importGpx';
import { API_URL, type TrailStats, type TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatBytes, formatDistance, formatElevation, formatMinutes } from '@/lib/format';
import { openProfile, showTrailOnMap } from '@/lib/navigation';
import { i18n, locale, t, useLanguage, useLanguagePreference, type LanguagePreference } from '@/lib/i18n';
import {
  colors,
  theme,
  themed,
  useThemePreference,
  useThemeScheme,
  type ThemePreference,
} from '@/lib/theme';

export default function HistoryScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const session = useAuth();
  const userId = session.status === 'signedIn' ? session.user.id : null;
  const history = useMyHistory(userId);

  // Sekmeye dönüldüğünde tazele (ör. az önce yeni rota kaydedildi). İlk açılışta hook zaten yüklüyor.
  const firstFocus = useRef(true);
  const { reload } = history;
  useFocusEffect(
    useCallback(() => {
      if (firstFocus.current) firstFocus.current = false;
      else {
        void reload();
        void favorites.reloadList(); // haritada yıldız eklenip çıkarılmış olabilir
        void myLists.reload();
      }
      void inbox.refreshCount(); // zil ve sekme rozeti
    }, [reload]),
  );

  if (session.status !== 'signedIn') {
    return (
      <View style={styles.container}>
        <AccountCard />
        <OfflineStrip hideWhenEmpty />
        <ComingSoon
          emoji="📊"
          title={t.history.comingSoonTitle}
          text={t.history.comingSoonText}
        />
        <FooterLinks />
      </View>
    );
  }

  /** Basılı tutunca: düzenle ya da sil. */
  function showActions(trail: TrailSummary) {
    Alert.alert(trail.title, undefined, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.common.delete, style: 'destructive', onPress: () => confirmDelete(trail) },
      { text: t.common.edit, onPress: () => router.push({ pathname: '/edit-trail', params: { id: trail.id } }) },
    ]);
  }

  function confirmDelete(trail: TrailSummary) {
    Alert.alert(t.history.deleteTitle, t.history.deleteBody(trail.title), [
      { text: t.common.cancel, style: 'cancel' },
      {
        text: t.common.delete,
        style: 'destructive',
        onPress: () =>
          history.remove(trail.id).catch((e: Error) => Alert.alert(t.common.deleteFailed, e.message)),
      },
    ]);
  }

  return (
    <FlatList
      style={styles.container}
      contentContainerStyle={styles.listContent}
      data={history.trails}
      keyExtractor={(item) => item.id}
      renderItem={({ item }) => (
        <TrailRow trail={item} onPress={() => showTrailOnMap(item.id)} onLongPress={() => showActions(item)} />
      )}
      refreshControl={
        <RefreshControl
          refreshing={history.refreshing}
          onRefresh={() => {
            void history.reload();
            void favorites.reloadList();
            void myLists.reload();
          }}
          colors={[colors.primary]}
        />
      }
      onEndReached={() => void history.loadMore()}
      onEndReachedThreshold={0.5}
      ListHeaderComponent={
        <>
          <AccountCard />
          {history.error && (
            <Pressable onPress={() => void history.reload()} style={styles.errorBox}>
              <Text style={styles.errorText}>{history.error}</Text>
              <Text style={styles.retry}>{t.common.retry}</Text>
            </Pressable>
          )}
          {history.stats && <StatsCard stats={history.stats} />}
          {userId && <ForYouStrip accountId={userId} />}
          <ImportGpxButton onImported={() => void history.reload()} />
          <PlannedStrip trails={history.planned} onLongPress={showActions} />
          <FavoritesStrip accountId={userId} />
          <ListsStrip accountId={userId} />
          <OfflineStrip />
          {history.status === 'ready' && history.total > 0 && (
            <View style={styles.sectionHeader}>
              <Text style={styles.sectionTitle}>{t.history.myWalks(history.total)}</Text>
              <Text style={styles.hint}>{t.history.myWalksHint}</Text>
            </View>
          )}
        </>
      }
      ListEmptyComponent={
        history.status === 'loading' ? (
          <ActivityIndicator style={styles.loading} color={colors.primary} />
        ) : history.status === 'ready' ? (
          <View style={styles.empty}>
            <Text style={styles.emptyEmoji}>🥾</Text>
            <Text style={styles.emptyText}>{t.history.empty}</Text>
          </View>
        ) : undefined
      }
      ListFooterComponent={
        history.loadingMore ? <ActivityIndicator style={styles.loading} color={colors.primary} /> : <FooterLinks />
      }
    />
  );
}

/** Haritada planladığım rotalar. Dokununca haritada açılır (oradan "Rotayı takip et"), basılı tutunca düzenle/sil. */
function PlannedStrip({ trails, onLongPress }: { trails: TrailSummary[]; onLongPress: (trail: TrailSummary) => void }) {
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
function FavoritesStrip({ accountId }: { accountId: string | null }) {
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
function ListsStrip({ accountId }: { accountId: string | null }) {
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
function OfflineStrip({ hideWhenEmpty = false }: { hideWhenEmpty?: boolean }) {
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

/** Başka uygulamada (Wikiloc, Strava, Garmin...) kaydedilmiş bir yürüyüşün GPX dosyasını ekler. */
function ImportGpxButton({ onImported }: { onImported: () => void }) {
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

/**
 * Listenin en altında, göze batmadan: hesap silme yanlışlıkla basılmasın diye "Çıkış yap"ın yanında değil.
 * Gizlilik politikası sunucudaki web sayfası (Google Play onu uygulamanın içinden de açılabilir istiyor).
 */
function FooterLinks() {
  const session = useAuth();
  return (
    <>
      <SettingsCard />
      <View style={styles.footer}>
        <Pressable
          onPress={() => void Linking.openURL(`${API_URL}/gizlilik`)}
          style={styles.footerLink}
          hitSlop={8}
          accessibilityRole="link"
        >
          <Text style={styles.footerLinkText}>{t.history.privacyPolicy}</Text>
        </Pressable>
        {session.status === 'signedIn' && (
          <Pressable onPress={() => router.push('/delete-account')} style={styles.footerLink} hitSlop={8}>
            <Text style={styles.footerLinkText}>{t.history.deleteAccount}</Text>
          </Pressable>
        )}
      </View>
    </>
  );
}

/** Görünüm ve dil: telefonun ayarına uy ya da elle seç. */
function SettingsCard() {
  const themePreference = useThemePreference();
  const languagePreference = useLanguagePreference();
  const themeOptions: { value: ThemePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'light', label: t.settings.light },
    { value: 'dark', label: t.settings.dark },
  ];
  // Dil adları her dilde kendi dilinde yazılır: İngilizce görünen biri "Türkçe"yi yine bulabilsin.
  const languageOptions: { value: LanguagePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'tr', label: 'Türkçe' },
    { value: 'en', label: 'English' },
  ];
  return (
    <View style={[styles.card, styles.settings]}>
      <Segmented
        label={t.settings.appearance}
        options={themeOptions}
        value={themePreference}
        onChange={(v) => theme.setPreference(v)}
      />
      <Segmented
        label={t.settings.language}
        options={languageOptions}
        value={languagePreference}
        onChange={(v) => i18n.setPreference(v)}
      />
    </View>
  );
}

function Segmented<T extends string>(props: {
  label: string;
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
}) {
  return (
    <View style={styles.themeRow}>
      <Text style={[styles.flex, styles.themeLabel]}>{props.label}</Text>
      <View style={styles.segments} accessibilityRole="radiogroup" accessibilityLabel={props.label}>
        {props.options.map((o) => (
          <Pressable
            key={o.value}
            onPress={() => props.onChange(o.value)}
            style={[styles.segment, props.value === o.value && styles.segmentActive]}
            accessibilityRole="radio"
            accessibilityState={{ checked: props.value === o.value }}
          >
            <Text style={[styles.segmentText, props.value === o.value && styles.segmentTextActive]}>{o.label}</Text>
          </Pressable>
        ))}
      </View>
    </View>
  );
}

/** Kim giriş yapmış; ya da giriş yap düğmesi. */
function AccountCard() {
  const session = useAuth();

  function onSignOut() {
    Alert.alert(t.history.signOutTitle, t.history.signOutBody, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.history.signOut, style: 'destructive', onPress: () => void auth.signOut() },
    ]);
  }

  return (
    <View style={[styles.card, styles.account]}>
      {session.status === 'signedIn' ? (
        <>
          <View style={styles.avatar}>
            <Text style={styles.avatarText}>{session.user.userName[0]?.toLocaleUpperCase(locale())}</Text>
          </View>
          <Pressable style={styles.flex} onPress={() => openProfile(session.user.userName)} accessibilityRole="link">
            <Text style={styles.name}>{session.user.userName}</Text>
            <Text style={styles.muted}>{session.user.email}</Text>
            <Text style={styles.profileLink}>{t.profile.viewMine}</Text>
            {session.user.emailConfirmed === false && (
              <Pressable onPress={() => router.push('/verify-email')} hitSlop={6} accessibilityRole="link">
                <Text style={styles.verifyLink}>{t.verifyEmail.notVerified}</Text>
              </Pressable>
            )}
          </Pressable>
          <View style={styles.accountActions}>
            <BellButton />
            <Pressable onPress={onSignOut} hitSlop={8}>
              <Text style={styles.signOut}>{t.history.signOut}</Text>
            </Pressable>
          </View>
        </>
      ) : (
        <>
          <Text style={[styles.flex, styles.muted]}>
            {session.status === 'loading' ? t.history.checkingSession : t.history.signInToSave}
          </Text>
          {session.status === 'signedOut' && (
            <Pressable onPress={() => router.push('/login')} style={styles.signIn}>
              <Text style={styles.signInText}>{t.common.signIn}</Text>
            </Pressable>
          )}
        </>
      )}
    </View>
  );
}

/** 🔔 3: bildirimler ekranı. Sayı okunmamışlar. */
function BellButton() {
  const { unread } = useInbox();
  return (
    <Pressable
      onPress={() => router.push('/notifications')}
      hitSlop={8}
      style={[styles.bell, unread > 0 && styles.bellUnread]}
      accessibilityRole="button"
      accessibilityLabel={t.notifications.openA11y(unread)}
    >
      <Text style={[styles.bellText, unread > 0 && styles.bellTextUnread]}>{t.notifications.open(unread)}</Text>
    </Pressable>
  );
}

/** "Bu ay 12,4 km yürüdün" + son 6 ay grafiği + tüm zamanlar. */
function StatsCard({ stats }: { stats: TrailStats }) {
  const { thisMonth, allTime, longest } = stats;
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
        <Pressable onPress={() => router.push('/heatmap')} style={styles.heatmapButton} accessibilityRole="button">
          <Text style={styles.heatmapText}>{t.heatmap.open}</Text>
        </Pressable>
      )}
    </View>
  );
}

function Total({ label, value }: { label: string; value: string }) {
  return (
    <View style={styles.total}>
      <Text style={styles.totalValue}>{value}</Text>
      <Text style={styles.totalLabel}>{label}</Text>
    </View>
  );
}

function TrailRow({ trail, onPress, onLongPress }: { trail: TrailSummary; onPress: () => void; onLongPress: () => void }) {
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

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  listContent: { paddingBottom: 24 },
  flex: { flex: 1 },
  card: { marginHorizontal: 12, marginTop: 12, padding: 14, borderRadius: 16, backgroundColor: colors.card, elevation: 2 },
  account: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  avatar: {
    width: 44,
    height: 44,
    borderRadius: 22,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  avatarText: { color: '#fff', fontSize: 20, fontWeight: '700' },
  name: { fontSize: 17, fontWeight: '700', color: colors.text },
  muted: { fontSize: 14, color: colors.muted },
  signOut: { fontSize: 15, fontWeight: '600', color: colors.danger },
  settings: { marginTop: 24, gap: 12 },
  themeRow: { flexDirection: 'row', alignItems: 'center' },
  themeLabel: { fontSize: 15, fontWeight: '600', color: colors.text },
  segments: { flexDirection: 'row', borderRadius: 18, borderWidth: 1, borderColor: colors.border, overflow: 'hidden' },
  segment: { paddingHorizontal: 12, paddingVertical: 7 },
  segmentActive: { backgroundColor: colors.primary },
  segmentText: { fontSize: 14, color: colors.text },
  segmentTextActive: { color: colors.onPrimary, fontWeight: '700' },
  footer: { flexDirection: 'row', justifyContent: 'center', gap: 16, marginTop: 24, marginBottom: 8 },
  footerLink: { padding: 8 },
  footerLinkText: { fontSize: 14, color: colors.muted, textDecorationLine: 'underline' },
  signIn: { backgroundColor: colors.primary, borderRadius: 20, paddingHorizontal: 16, paddingVertical: 8 },
  signInText: { color: '#fff', fontSize: 15, fontWeight: '700' },
  hero: { fontSize: 28, fontWeight: '800', color: colors.text, marginVertical: 2 },
  chart: { marginTop: 12 },
  totals: {
    flexDirection: 'row',
    marginTop: 14,
    paddingTop: 12,
    borderTopWidth: 1,
    borderTopColor: colors.border,
  },
  total: { flex: 1, alignItems: 'center' },
  totalValue: { fontSize: 17, fontWeight: '700', color: colors.text, fontVariant: ['tabular-nums'] },
  totalLabel: { fontSize: 12, color: colors.muted, marginTop: 2 },
  longest: { marginTop: 10, textAlign: 'center' },
  profileLink: { fontSize: 13, fontWeight: '600', color: colors.primaryDark, marginTop: 2 },
  accountActions: { alignItems: 'flex-end', gap: 10 },
  bell: { borderRadius: 14, paddingHorizontal: 10, paddingVertical: 4, borderWidth: 1, borderColor: colors.border },
  bellUnread: { backgroundColor: colors.danger, borderColor: colors.danger },
  bellText: { fontSize: 14, color: colors.text },
  bellTextUnread: { color: '#fff', fontWeight: '700' },
  verifyLink: { fontSize: 13, fontWeight: '600', color: colors.warning, marginTop: 6 },
  heatmapButton: {
    marginTop: 12,
    height: 40,
    borderRadius: 20,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 1,
    borderColor: colors.border,
  },
  heatmapText: { fontSize: 15, fontWeight: '600', color: colors.primaryDark },
  sectionHeader: { marginHorizontal: 16, marginTop: 20 },
  sectionTitle: { fontSize: 17, fontWeight: '700', color: colors.text },
  favoriteRow: { gap: 10, paddingVertical: 6, paddingRight: 4 },
  favoriteCard: { width: 170, marginHorizontal: 0, marginTop: 0, padding: 12, gap: 4 },
  favoriteTitle: { fontSize: 15, fontWeight: '700', color: colors.text },
  newListCard: { width: 130, alignItems: 'center', justifyContent: 'center' },
  newListText: { fontSize: 15, fontWeight: '700', color: colors.primaryDark, textAlign: 'center' },
  hint: { fontSize: 12, color: colors.muted, marginTop: 2 },
  row: { flexDirection: 'row', alignItems: 'center', marginTop: 8 },
  rowTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
  rowStats: { fontSize: 14, color: colors.text, marginTop: 4 },
  chevron: { fontSize: 26, color: colors.muted, marginLeft: 8 },
  errorBox: { marginHorizontal: 12, marginTop: 12, padding: 12, borderRadius: 12, backgroundColor: colors.warningBackground },
  errorText: { fontSize: 14, color: colors.warning },
  retry: { fontSize: 14, fontWeight: '700', color: colors.primary, marginTop: 4 },
  loading: { marginTop: 32 },
  importButton: { alignItems: 'center', minHeight: 64, justifyContent: 'center' },
  importTitle: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
  empty: { alignItems: 'center', padding: 32 },
  emptyEmoji: { fontSize: 48 },
  emptyText: { fontSize: 15, color: colors.muted, textAlign: 'center', marginTop: 8, lineHeight: 22 },
}));
