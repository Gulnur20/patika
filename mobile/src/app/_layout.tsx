import { DarkTheme, DefaultTheme, Stack, ThemeProvider, type Theme } from 'expo-router';
import { useEffect } from 'react';
import { StatusBar } from 'expo-status-bar';

import { t, useLanguage } from '@/lib/i18n';
import { colors, useThemeScheme, type Scheme } from '@/lib/theme';
// Arka plan konum görevinin uygulama açılır açılmaz tanımlanması gerekiyor.
import '@/features/recording/tracker';
import { auth } from '@/features/auth/store';
import { pendingPhotos } from '@/features/photos/pendingPhotos';
import { setupPush } from '@/features/notifications/push';

// Kayıtlı oturumu (token) telefonun güvenli deposundan erkenden okumaya başla. Sonra, yürüyüşte
// çekilip internet olmadığı için yüklenemeyen fotoğraflar varsa onları sessizce tekrar dene.
void auth
  .ensureLoaded()
  .then(() => (auth.getState().status === 'signedIn' ? pendingPhotos.upload() : null))
  .catch((e) => console.warn('Bekleyen fotoğraflar yüklenemedi', e));

// Giriş ekranı doğrudan açılsa bile altında sekmeler olsun (geri tuşu boşa düşmesin).
export const unstable_settings = { anchor: '(tabs)' };

// Kök: sekmeler + üstte açılan giriş, şifre sıfırlama, e-posta doğrulama, rota düzenleme, fotoğraf, rota takibi ve hesap silme ekranları.
export default function RootLayout() {
  const scheme = useThemeScheme();
  useLanguage(); // ekran başlıkları da dil değişince güncellensin

  // Telefon bildirimleri: gezinme hazır olduktan sonra (bildirime dokunarak açıldıysa rotaya gidilecek).
  useEffect(() => {
    setupPush().catch((e) => console.warn('Bildirimler kurulamadı', e));
  }, []);
  return (
    <ThemeProvider value={navigationTheme(scheme)}>
      <StatusBar style={scheme === 'dark' ? 'light' : 'dark'} />
      <Stack screenOptions={{ headerTitleStyle: { color: colors.text } }}>
        <Stack.Screen name="(tabs)" options={{ headerShown: false }} />
        <Stack.Screen name="login" options={{ title: t.screens.account, presentation: 'modal' }} />
        <Stack.Screen name="forgot-password" options={{ title: t.screens.resetPassword, presentation: 'modal' }} />
        <Stack.Screen name="verify-email" options={{ title: t.screens.verifyEmail, presentation: 'modal' }} />
        <Stack.Screen name="edit-trail" options={{ title: t.screens.editTrail, presentation: 'modal' }} />
        <Stack.Screen
          name="photos"
          options={{ headerShown: false, presentation: 'fullScreenModal', animation: 'fade' }}
        />
        <Stack.Screen name="follow" options={{ headerShown: false, presentation: 'fullScreenModal' }} />
        <Stack.Screen name="heatmap" options={{ headerShown: false, presentation: 'fullScreenModal' }} />
        <Stack.Screen name="plan" options={{ headerShown: false, presentation: 'fullScreenModal' }} />
        <Stack.Screen name="reviews" options={{ title: t.screens.reviews, presentation: 'modal' }} />
        <Stack.Screen name="conditions" options={{ title: t.screens.conditions, presentation: 'modal' }} />
        <Stack.Screen name="notifications" options={{ title: t.screens.notifications, presentation: 'modal' }} />
        <Stack.Screen name="user" options={{ title: '', presentation: 'modal' }} />
        <Stack.Screen name="list" options={{ title: '', presentation: 'modal' }} />
        <Stack.Screen name="add-to-list" options={{ title: t.screens.addToList, presentation: 'modal' }} />
        <Stack.Screen name="edit-list" options={{ title: t.screens.newList, presentation: 'modal' }} />
        <Stack.Screen name="onboarding" options={{ headerShown: false, presentation: 'fullScreenModal', animation: 'fade' }} />
        <Stack.Screen name="delete-account" options={{ title: t.screens.deleteAccount, presentation: 'modal' }} />
        <Stack.Screen name="settings" options={{ title: t.screens.settings, presentation: 'modal' }} />
        <Stack.Screen name="goal" options={{ title: t.screens.goal, presentation: 'modal' }} />
        <Stack.Screen name="share" options={{ title: t.screens.share, presentation: 'modal' }} />
        <Stack.Screen name="long-trails" options={{ title: t.screens.longTrails, presentation: 'modal' }} />
        <Stack.Screen name="long-trail" options={{ title: '', presentation: 'modal' }} />
        <Stack.Screen name="schedule" options={{ title: t.screens.schedule, presentation: 'modal' }} />
        <Stack.Screen name="year" options={{ title: t.screens.year, presentation: 'modal' }} />
      </Stack>
    </ThemeProvider>
  );
}

/** Başlık çubuğu, sekme çubuğu ve ekran zemini bizim renklerimizle (gezinme kütüphanesinin teması). */
function navigationTheme(scheme: Scheme): Theme {
  const base = scheme === 'dark' ? DarkTheme : DefaultTheme;
  return {
    ...base,
    colors: {
      ...base.colors,
      primary: colors.primaryDark,
      background: colors.background,
      card: colors.card,
      text: colors.text,
      border: colors.border,
    },
  };
}
