export const AI_CONFIG_STORAGE_KEY = 'cadence_study_ai_config';
export const DEFAULT_AI_BASE_URL = 'https://integrate.api.nvidia.com/v1';
export const DEFAULT_AI_MODEL = 'meta/llama-3.1-8b-instruct';

export interface AiConfig {
  apiKey: string;
  baseUrl: string;
  model: string;
}

export const DEFAULT_AI_CONFIG: AiConfig = {
  apiKey: '',
  baseUrl: DEFAULT_AI_BASE_URL,
  model: DEFAULT_AI_MODEL,
};
