import type { CapacitorConfig } from '@capacitor/cli';

const config: CapacitorConfig = {
  appId: 'app.skillsync.mobile',
  appName: 'SkillSync',
  webDir: 'dist',
  backgroundColor: '#0e2c24',
  android: { backgroundColor: '#0e2c24' },
  ios: { backgroundColor: '#0e2c24' },
  plugins: {
    SplashScreen: {
      launchShowDuration: 1200,
      backgroundColor: '#0e2c24',
      showSpinner: false,
    },
    StatusBar: { style: 'DARK', backgroundColor: '#0e2c24' },
  },
};

export default config;
