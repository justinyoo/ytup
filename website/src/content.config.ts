import { defineCollection } from 'astro:content';
import { docsSchema } from '@astrojs/starlight/schema';
import { ytupDocsLoader } from './loaders/ytupDocsLoader';

export const collections = {
  docs: defineCollection({
    loader: ytupDocsLoader(),
    schema: docsSchema(),
  }),
};
