import { Capacitor } from '@capacitor/core';
import { SplashScreen } from '@capacitor/splash-screen';
import { StatusBar, Style } from '@capacitor/status-bar';

/** Native shell setup when running inside Capacitor; a no-op on the web. */
export async function initNative(): Promise<void> {
  if (!Capacitor.isNativePlatform()) return;
  try {
    await StatusBar.setStyle({ style: Style.Dark });
    await StatusBar.setBackgroundColor({ color: '#0e2c24' });
  } catch { /* status bar is cosmetic */ }
  try { await SplashScreen.hide(); } catch { /* already hidden */ }
}
