import { router } from 'expo-router';
import { Alert, Pressable, StyleSheet, Text, View } from 'react-native';

import { ComingSoon } from '@/components/ComingSoon';
import { auth, useAuth } from '@/features/auth/store';
import { colors } from '@/lib/theme';

export default function HistoryScreen() {
  const session = useAuth();

  function onSignOut() {
    Alert.alert('Çıkış yap?', 'Kaydettiğin rotalar silinmez, tekrar giriş yapınca görürsün.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Çıkış yap', style: 'destructive', onPress: () => void auth.signOut() },
    ]);
  }

  return (
    <View style={styles.container}>
      {/* Hesap kartı: kim giriş yapmış, ya da giriş yap düğmesi */}
      <View style={styles.card}>
        {session.status === 'signedIn' ? (
          <>
            <View style={styles.avatar}>
              <Text style={styles.avatarText}>{session.user.userName[0]?.toLocaleUpperCase('tr-TR')}</Text>
            </View>
            <View style={styles.who}>
              <Text style={styles.name}>{session.user.userName}</Text>
              <Text style={styles.email}>{session.user.email}</Text>
            </View>
            <Pressable onPress={onSignOut} hitSlop={8}>
              <Text style={styles.signOut}>Çıkış yap</Text>
            </Pressable>
          </>
        ) : (
          <>
            <Text style={[styles.who, styles.email]}>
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

      <ComingSoon
        emoji="📊"
        title="Geçmiş yürüyüşler"
        text="Yakında: kaydettiğin tüm yürüyüşler ve “Bu ay 42 km yürüdün” gibi istatistikler."
      />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  card: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    margin: 12,
    padding: 14,
    borderRadius: 16,
    backgroundColor: colors.card,
    elevation: 2,
  },
  avatar: {
    width: 44,
    height: 44,
    borderRadius: 22,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  avatarText: { color: '#fff', fontSize: 20, fontWeight: '700' },
  who: { flex: 1 },
  name: { fontSize: 17, fontWeight: '700', color: colors.text },
  email: { fontSize: 14, color: colors.muted },
  signOut: { fontSize: 15, fontWeight: '600', color: colors.danger },
  signIn: { backgroundColor: colors.primary, borderRadius: 20, paddingHorizontal: 16, paddingVertical: 8 },
  signInText: { color: '#fff', fontSize: 15, fontWeight: '700' },
});
