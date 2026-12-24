import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AI_CONFIG_STORAGE_KEY } from './core/ai-config/ai-config.model';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    localStorage.removeItem(AI_CONFIG_STORAGE_KEY);
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([])],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render brand name and Demo / Mock Mode badge by default', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.textContent).toContain('CadenceStudy');
    expect(compiled.textContent).toContain('Demo / Mock Mode');
  });
});
