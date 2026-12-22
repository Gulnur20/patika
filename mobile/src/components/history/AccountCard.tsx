import { router } from 'expo-router';
import { Alert, Linking, Pressable, Text, View } from 'react-native';

import { auth, useAuth } from '@/features/auth/store';
import { useInbox } from '@/features/notifications/store';
import { API_URL } from '@/lib/api';
import { openProfile } from '@/lib/navigation';
import { locale, t } from '@/lib/i18n';

import { SettingsCard } from './SettingsCard';
import { styles } from './styles';

// Geçmiş ekranının üstü: hesap kartı, bildirim zili ve alttaki bağlantılar.

/** Kim giriş yapmış; ya da giriş yap düğmesi. */
export function AccountCard() {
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
export function BellButton() {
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

/**
 * Listenin en altında, göze batmadan: hesap silme yanlışlıkla basılmasın diye "Çıkış yap"ın yanında değil.
 * Gizlilik politikası sunucudaki web sayfası (Google Play onu uygulamanın içinden de açılabilir istiyor).
 */
export function FooterLinks() {
  const session = useAuth();
  return (
    <>
      <SettingsCard />
      <View style={styles.footer}>
        <Pressable
          onPress={() => router.push('/onboarding')}
          style={styles.footerLink}
          hitSlop={8}
          accessibilityRole="button"
        >
          <Text style={styles.footerLinkText}>{t.onboarding.replay}</Text>
        </Pressable>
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
