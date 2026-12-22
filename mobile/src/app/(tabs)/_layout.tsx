import { router, Tabs } from 'expo-router';
import { useEffect } from 'react';
import { Text } from 'react-native';

import { useInbox } from '@/features/notifications/store';
import { t, useLanguage } from '@/lib/i18n';
import { onboarding } from '@/lib/onboarding';
import { colors, useThemeScheme } from '@/lib/theme';

// Alt menü (tab bar): Keşfet · Kaydet · Geçmiş
const icon = (emoji: string) =>
  function TabIcon({ focused }: { focused: boolean }) {
    return <Text style={{ fontSize: 20, opacity: focused ? 1 : 0.5 }}>{emoji}</Text>;
  };

export default function TabsLayout() {
  const scheme = useThemeScheme(); // tema değişince yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince sekme adları da
  const { unread } = useInbox(); // Geçmiş sekmesinde okunmamış bildirim sayısı

  // İlk açılışta tanıtım (sekmeler kurulduktan sonra: gezinme hazır olsun).
  useEffect(() => {
    void onboarding.shouldShow().then((show) => show && router.push('/onboarding'));
  }, []);
  return (
    <Tabs
      screenOptions={{
        tabBarActiveTintColor: scheme === 'dark' ? colors.primaryDark : colors.primary,
        headerTitleStyle: { color: colors.text },
      }}
    >
      <Tabs.Screen name="index" options={{ title: t.screens.explore, headerShown: false, tabBarIcon: icon('🗺️') }} />
      <Tabs.Screen name="record" options={{ title: t.screens.record, tabBarIcon: icon('🥾') }} />
      <Tabs.Screen
        name="history"
        options={{
          title: t.screens.history,
          tabBarIcon: icon('📊'),
          tabBarBadge: unread > 0 ? (unread > 99 ? '99+' : unread) : undefined,
        }}
      />
    </Tabs>
  );
}
