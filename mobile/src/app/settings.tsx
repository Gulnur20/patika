import { router } from 'expo-router';
import { Alert, Linking, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';

import { SettingsCard } from '@/components/history/SettingsCard';
import { auth, useAuth } from '@/features/auth/store';
import { API_URL } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

/**
 * Ayarlar: görünüm, renk ve dil; hesap (çıkış); tanıtım, gizlilik politikası ve hesap silme.
 * Hesap silme yanlışlıkla basılmasın diye en altta, "Çıkış yap"tan ayrı. Gizlilik politikası sunucudaki
 * web sayfası (Google Play onu uygulamanın içinden de açılabilir istiyor).
 */
export default function SettingsScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const session = useAuth();
  const signedIn = session.status === 'signedIn';

  function onSignOut() {
    Alert.alert(t.history.signOutTitle, t.history.signOutBody, [
      { text: t.common.cancel, style: 'cancel' },
      {
        text: t.history.signOut,
        style: 'destructive',
        onPress: () => {
          void auth.signOut();
          router.back();
        },
      },
    ]);
  }

  return (
    <ScrollView style={styles.container} contentContainerStyle={styles.content}>
      <Text style={styles.section}>{t.settings.look}</Text>
      <SettingsCard />

      {signedIn && (
        <>
          <Text style={styles.section}>{t.settings.account}</Text>
          <View style={styles.card}>
            <View style={styles.accountInfo}>
              <Text style={styles.name}>{session.user.userName}</Text>
              <Text style={styles.muted}>{session.user.email}</Text>
            </View>
            <Item label={t.history.signOut} danger onPress={onSignOut} />
          </View>
        </>
      )}

      <Text style={styles.section}>{t.settings.more}</Text>
      <View style={styles.card}>
        <Item label={t.onboarding.replay} onPress={() => router.push('/onboarding')} first />
        <Item label={t.history.privacyPolicy} onPress={() => void Linking.openURL(`${API_URL}/gizlilik`)} />
        {signedIn && <Item label={t.history.deleteAccount} danger onPress={() => router.push('/delete-account')} />}
      </View>
    </ScrollView>
  );
}

function Item({ label, onPress, danger, first }: { label: string; onPress: () => void; danger?: boolean; first?: boolean }) {
  return (
    <Pressable
      onPress={onPress}
      style={({ pressed }) => [styles.item, !first && styles.itemBorder, pressed && { opacity: 0.6 }]}
      accessibilityRole="button"
    >
      <Text style={[styles.itemText, danger && styles.danger]}>{label}</Text>
      {!danger && <Text style={styles.chevron}>›</Text>}
    </Pressable>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { paddingBottom: 32 },
  section: { fontSize: 13, fontWeight: '700', color: colors.muted, marginHorizontal: 20, marginTop: 24, textTransform: 'uppercase', letterSpacing: 0.5 },
  card: { marginHorizontal: 12, marginTop: 8, paddingHorizontal: 14, borderRadius: 16, backgroundColor: colors.card, ...shadow(1) },
  accountInfo: { paddingVertical: 14, gap: 2 },
  name: { fontSize: 16, fontWeight: '700', color: colors.text },
  muted: { fontSize: 14, color: colors.muted },
  item: { flexDirection: 'row', alignItems: 'center', minHeight: 52 },
  itemBorder: { borderTopWidth: StyleSheet.hairlineWidth, borderTopColor: colors.border },
  itemText: { flex: 1, fontSize: 16, color: colors.text },
  danger: { color: colors.danger, fontWeight: '600' },
  chevron: { fontSize: 22, color: colors.muted },
}));
