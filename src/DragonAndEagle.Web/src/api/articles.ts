import { getJson } from './http'

export interface ArticleSummary {
  number: number
  title: string
  sourceUrl: string | null
  bilibiliUrl: string | null
  imageCount: number
}

export interface Article extends ArticleSummary {
  body: string
}

export const fetchArticles = () => getJson<ArticleSummary[]>('/api/articles')

export const fetchArticle = (n: number) => getJson<Article>(`/api/articles/${n}`)
