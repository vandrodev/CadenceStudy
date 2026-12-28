import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';

// Mandatory legacy BYOK cleanup: purge any previously stored client AI config.
try {
  localStorage.removeItem('cadence_study_ai_config');
} catch {
  // Ignore storage access errors in restricted environments.
}

bootstrapApplication(App, appConfig).catch((err) => console.error(err));
