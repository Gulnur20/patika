import { router } from 'expo-router';
import { Pressable, Text, View } from 'react-native';

import { useAuth } from '@/features/auth/store';
import { useInbox } from '@/features/notifications/store';
import { openProfile } from '@/lib/navigation';
import { locale, t } from '@/lib/i18n';

import { styles } from './styles';

// Geçmiş ekranının üstü: kim giriş yapmış, bildirim zili ve ayarlar. Çıkış, dil, tema gibi seyrek
// kullanılanlar Ayarlar ekranında (⚙️); burada kalabalık etmesinler.

/** Kim giriş yapmış; ya da giriş yap düğmesi. */
export function AccountCard() {
  const session = useAuth();

  return (
    <View style={[styles.card, styles.account]}>
      {session.status === 'signedIn' ? (
        <>
          <View style={styles.avatar}>
            <Text style={styles.avatarText}>{session.user.userName[0]?.toLocaleUpperCase(locale())}</Text>
          </View>
          <Pressable style={styles.flex} onPress={() => openProfile(session.user.userName)} accessibilityRole="link">
            <Text style={styles.name} numberOfLines={1}>
              {session.user.userName}
            </Text>
            <Text style={styles.profileLink}>{t.profile.viewMine}</Text>
            {session.user.emailConfirmed === false && (
              <Pressable onPress={() => router.push('/verify-email')} hitSlop={6} accessibilityRole="link">
                <Text style={styles.verifyLink}>{t.verifyEmail.notVerified}</Text>
              </Pressable>
            )}
          </Pressable>
          <BellButton />
          <SettingsButton />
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
          <SettingsButton />
        </>
      )}
    </View>
  );
}

/** 🔔 3: bildirimler ekranı. Sayı okunmamışlar. */
export function BellButton() {
  const { unread } = useInbox();
  return (
    <Pressable
      onPress={() => router.push('/notifications')}
      hitSlop={8}
      style={[styles.iconButton, unread > 0 && styles.bellUnread]}
      accessibilityRole="button"
      accessibilityLabel={t.notifications.openA11y(unread)}
    >
      <Text style={[styles.bellText, unread > 0 && styles.bellTextUnread]}>{t.notifications.open(unread)}</Text>
    </Pressable>
  );
}

/** ⚙️: görünüm, dil, hesap ve diğer bağlantılar. */
function SettingsButton() {
  return (
    <Pressable
      onPress={() => router.push('/settings')}
      hitSlop={8}
      style={styles.iconButton}
      accessibilityRole="button"
      accessibilityLabel={t.settings.openA11y}
    >
      <Text style={styles.bellText}>⚙️</Text>
    </Pressable>
  );
}
