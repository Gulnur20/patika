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
import { MonthlyBars } from '@/components/MonthlyBars';
import { auth, useAuth } from '@/features/auth/store';
import { favorites, useFavoriteList } from '@/features/favorites/store';
import { useMyHistory } from '@/features/history/useMyHistory';
import { offlineTrails, useOfflineTrails, type OfflineTrail } from '@/features/offline/store';
import { importGpxFromDevice } from '@/features/trails/importGpx';
import { API_URL, type TrailStats, type TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatBytes, formatDistance, formatElevation, formatMinutes } from '@/lib/format';
import { showTrailOnMap } from '@/lib/navigation';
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
      }
    }, [reload]),
  );

  if (session.status !== 'signedIn') {
    return (
      <View style={styles.container}>
        <AccountCard />
        <OfflineStrip hideWhenEmpty />
        <ComingSoon
          emoji="📊"
          title="Geçmiş yürüyüşler"
          text="Giriş yapınca kaydettiğin yürüyüşler ve “Bu ay 42 km yürüdün” gibi istatistikler burada görünür."
        />
        <FooterLinks />
      </View>
    );
  }

  /** Basılı tutunca: düzenle ya da sil. */
  function showActions(trail: TrailSummary) {
    Alert.alert(trail.title, undefined, [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Sil', style: 'destructive', onPress: () => confirmDelete(trail) },
      { text: 'Düzenle', onPress: () => router.push({ pathname: '/edit-trail', params: { id: trail.id } }) },
    ]);
  }

  function confirmDelete(trail: TrailSummary) {
    Alert.alert('Rotayı sil?', `“${trail.title}” kalıcı olarak silinecek.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Sil',
        style: 'destructive',
        onPress: () =>
          history.remove(trail.id).catch((e: Error) => Alert.alert('Silinemedi', e.message)),
      },
    ]);
  }

  return (
    <FlatList
      style={styles.container}
      contentContainerStyle={styles.listContent}
      data={history.trails}
      keyExtractor={(t) => t.id}
      renderItem={({ item }) => (
        <TrailRow trail={item} onPress={() => showTrailOnMap(item.id)} onLongPress={() => showActions(item)} />
      )}
      refreshControl={
        <RefreshControl
          refreshing={history.refreshing}
          onRefresh={() => {
            void history.reload();
            void favorites.reloadList();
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
              <Text style={styles.retry}>Tekrar dene</Text>
            </Pressable>
          )}
          {history.stats && <StatsCard stats={history.stats} />}
          <ImportGpxButton onImported={() => void history.reload()} />
          <FavoritesStrip accountId={userId} />
          <OfflineStrip />
          {history.status === 'ready' && history.total > 0 && (
            <View style={styles.sectionHeader}>
              <Text style={styles.sectionTitle}>Yürüyüşlerim ({history.total})</Text>
              <Text style={styles.hint}>Haritada görmek için dokun, düzenlemek ya da silmek için basılı tut</Text>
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
            <Text style={styles.emptyText}>Henüz yürüyüş yok. Kaydet sekmesinden ilk yürüyüşünü başlat ya da GPX dosyası ekle!</Text>
          </View>
        ) : undefined
      }
      ListFooterComponent={
        history.loadingMore ? <ActivityIndicator style={styles.loading} color={colors.primary} /> : <FooterLinks />
      }
    />
  );
}

/** Yıldızlanan rotalar, yatay kayan kartlar. Dokununca haritada açılır. Hiç favori yoksa nasıl ekleneceğini söyler. */
function FavoritesStrip({ accountId }: { accountId: string | null }) {
  const list = useFavoriteList(accountId);
  if (!list) return null;

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>
        Favorilerim{list.status === 'done' && list.total > 0 ? ` (${list.total})` : ''}
      </Text>
      {list.status === 'loading' && <ActivityIndicator style={styles.loading} color={colors.primary} />}
      {list.status === 'error' && (
        <Pressable onPress={() => void favorites.reloadList()}>
          <Text style={styles.errorText}>{list.message}</Text>
          <Text style={styles.retry}>Tekrar dene</Text>
        </Pressable>
      )}
      {list.status === 'done' && list.trails.length === 0 && (
        <Text style={styles.hint}>Haritada bir rotaya dokunup ☆ ile favorilerine ekleyebilirsin.</Text>
      )}
      {list.status === 'done' && list.trails.length > 0 && (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
          {list.trails.map((t) => (
            <Pressable
              key={t.id}
              onPress={() => showTrailOnMap(t.id)}
              style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
              accessibilityLabel={`${t.title}, haritada göster`}
            >
              <Text style={styles.favoriteTitle} numberOfLines={2}>
                ★ {t.title}
              </Text>
              <Text style={styles.muted}>
                <Text style={{ color: difficultyColor[t.difficulty], fontWeight: '700' }}>
                  {difficultyLabel[t.difficulty]}
                </Text>
                {` · ${formatDistance(t.distanceMeters)}`}
              </Text>
            </Pressable>
          ))}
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

  const total = trails.reduce((sum, t) => sum + t.bytes, 0);

  function confirmRemove(trail: OfflineTrail) {
    Alert.alert(
      'Telefondan silinsin mi?',
      `“${trail.title}” ve haritası telefondan silinecek. Rota sunucuda kalır, sonra yine indirebilirsin.`,
      [
        { text: 'Vazgeç', style: 'cancel' },
        { text: 'Sil', style: 'destructive', onPress: () => void offlineTrails.remove(trail.id) },
      ],
    );
  }

  return (
    <View style={styles.sectionHeader}>
      <Text style={styles.sectionTitle}>
        Telefondaki rotalar{trails.length > 0 ? ` (${trails.length} · ${formatBytes(total)})` : ''}
      </Text>
      {trails.length === 0 ? (
        <Text style={styles.hint}>Haritada bir rotanın kartındaki ⬇ İndir ile internetsiz de açıp takip edebilirsin.</Text>
      ) : (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.favoriteRow}>
          {trails.map((t) => (
            <Pressable
              key={t.id}
              onPress={() => showTrailOnMap(t.id)}
              onLongPress={() => confirmRemove(t)}
              style={({ pressed }) => [styles.card, styles.favoriteCard, pressed && { opacity: 0.7 }]}
              accessibilityRole="button"
              accessibilityLabel={`${t.title}, haritada göster; silmek için basılı tut`}
            >
              <Text style={styles.favoriteTitle} numberOfLines={2}>
                📥 {t.title}
              </Text>
              <Text style={styles.muted}>
                {formatDistance(t.distanceMeters)} · {formatBytes(t.bytes)}
              </Text>
              {t.missingTiles > 0 && <Text style={styles.errorText}>Harita eksik</Text>}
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
      Alert.alert('Rota eklendi', `“${trail.title}” · ${formatDistance(trail.distanceMeters)}`, [
        { text: 'Tamam', style: 'cancel' },
        { text: 'Haritada göster', onPress: () => showTrailOnMap(trail.id) },
      ]);
    } catch (e) {
      Alert.alert('GPX eklenemedi', e instanceof Error ? e.message : String(e));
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
      accessibilityLabel="GPX dosyasından yürüyüş ekle"
    >
      {busy ? (
        <ActivityIndicator color={colors.primary} />
      ) : (
        <>
          <Text style={styles.importTitle}>📥 GPX dosyasından ekle</Text>
          <Text style={styles.hint}>Başka uygulamada kaydettiğin yürüyüşleri getir</Text>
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
      <ThemePicker />
      <View style={styles.footer}>
        <Pressable
          onPress={() => void Linking.openURL(`${API_URL}/gizlilik`)}
          style={styles.footerLink}
          hitSlop={8}
          accessibilityRole="link"
        >
          <Text style={styles.footerLinkText}>Gizlilik politikası</Text>
        </Pressable>
        {session.status === 'signedIn' && (
          <Pressable onPress={() => router.push('/delete-account')} style={styles.footerLink} hitSlop={8}>
            <Text style={styles.footerLinkText}>Hesabımı sil</Text>
          </Pressable>
        )}
      </View>
    </>
  );
}

const THEME_OPTIONS: { value: ThemePreference; label: string }[] = [
  { value: 'system', label: 'Sistem' },
  { value: 'light', label: 'Açık' },
  { value: 'dark', label: 'Koyu' },
];

/** Görünüm: telefonun ayarına uy ya da hep açık / hep koyu. */
function ThemePicker() {
  const preference = useThemePreference();
  return (
    <View style={[styles.card, styles.themeRow]}>
      <Text style={[styles.flex, styles.themeLabel]}>Görünüm</Text>
      <View style={styles.segments} accessibilityRole="radiogroup">
        {THEME_OPTIONS.map((o) => (
          <Pressable
            key={o.value}
            onPress={() => theme.setPreference(o.value)}
            style={[styles.segment, preference === o.value && styles.segmentActive]}
            accessibilityRole="radio"
            accessibilityState={{ checked: preference === o.value }}
          >
            <Text style={[styles.segmentText, preference === o.value && styles.segmentTextActive]}>{o.label}</Text>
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
    Alert.alert('Çıkış yap?', 'Kaydettiğin rotalar silinmez, tekrar giriş yapınca görürsün.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Çıkış yap', style: 'destructive', onPress: () => void auth.signOut() },
    ]);
  }

  return (
    <View style={[styles.card, styles.account]}>
      {session.status === 'signedIn' ? (
        <>
          <View style={styles.avatar}>
            <Text style={styles.avatarText}>{session.user.userName[0]?.toLocaleUpperCase('tr-TR')}</Text>
          </View>
          <View style={styles.flex}>
            <Text style={styles.name}>{session.user.userName}</Text>
            <Text style={styles.muted}>{session.user.email}</Text>
          </View>
          <Pressable onPress={onSignOut} hitSlop={8}>
            <Text style={styles.signOut}>Çıkış yap</Text>
          </Pressable>
        </>
      ) : (
        <>
          <Text style={[styles.flex, styles.muted]}>
            {session.status === 'loading' ? 'Oturum kontrol ediliyor…' : 'Yürüyüşlerini kaydetmek için giriş yap.'}
          </Text>
          {session.status === 'signedOut' && (
            <Pressable onPress={() => router.push('/login')} style={styles.signIn}>
              <Text style={styles.signInText}>Giriş yap</Text>
            </Pressable>
          )}
        </>
      )}
    </View>
  );
}

/** "Bu ay 12,4 km yürüdün" + son 6 ay grafiği + tüm zamanlar. */
function StatsCard({ stats }: { stats: TrailStats }) {
  const { thisMonth, allTime, longest } = stats;
  return (
    <View style={styles.card}>
      <Text style={styles.muted}>Bu ay</Text>
      <Text style={styles.hero}>
        {thisMonth.trailCount > 0 ? `${formatDistance(thisMonth.distanceMeters)} yürüdün` : 'Henüz yürümedin'}
      </Text>
      {thisMonth.trailCount > 0 && (
        <Text style={styles.muted}>
          {thisMonth.trailCount} yürüyüş · {Math.round(thisMonth.elevationGainMeters)} m yokuş
          {thisMonth.durationSeconds > 0 ? ` · ${formatMinutes(thisMonth.durationSeconds / 60)}` : ''}
        </Text>
      )}

      <View style={styles.chart}>
        <MonthlyBars months={stats.lastMonths} />
      </View>

      <View style={styles.totals}>
        <Total label="Toplam yürüyüş" value={String(allTime.trailCount)} />
        <Total label="Toplam mesafe" value={formatDistance(allTime.distanceMeters)} />
        <Total label="Toplam yokuş" value={`${Math.round(allTime.elevationGainMeters)} m`} />
      </View>
      {longest && (
        <Text style={[styles.muted, styles.longest]} numberOfLines={1}>
          🏆 En uzun: {longest.title} ({formatDistance(longest.distanceMeters)})
        </Text>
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
  const date = new Date(trail.createdAt).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });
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
          {trail.hasElevation ? ` · ${formatElevation(trail)} yokuş` : ''} · {duration}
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
  themeRow: { flexDirection: 'row', alignItems: 'center', marginTop: 24 },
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
  sectionHeader: { marginHorizontal: 16, marginTop: 20 },
  sectionTitle: { fontSize: 17, fontWeight: '700', color: colors.text },
  favoriteRow: { gap: 10, paddingVertical: 6, paddingRight: 4 },
  favoriteCard: { width: 170, marginHorizontal: 0, marginTop: 0, padding: 12, gap: 4 },
  favoriteTitle: { fontSize: 15, fontWeight: '700', color: colors.text },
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
