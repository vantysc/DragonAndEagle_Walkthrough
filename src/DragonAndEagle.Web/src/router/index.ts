import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import ArticleListView from '@/views/ArticleListView.vue'

export const routes: RouteRecordRaw[] = [
  {
    path: '/',
    name: 'articles',
    // 首頁就是目錄，沒必要延後載入
    component: ArticleListView,
  },
  {
    path: '/plan',
    name: 'plan',
    component: () => import('@/views/PlanView.vue'),
  },
  {
    path: '/loadout',
    name: 'loadout',
    component: () => import('@/views/LoadoutView.vue'),
  },
  {
    path: '/search',
    name: 'search',
    component: () => import('@/views/SearchView.vue'),
  },
  {
    path: '/articles/:number(\\d+)',
    name: 'article',
    component: () => import('@/views/ArticleView.vue'),
    props: true,
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('@/views/NotFoundView.vue'),
  },
]

export const router = createRouter({
  history: createWebHistory(),
  routes,
  scrollBehavior(to, _from, saved) {
    // 上一頁回來要停在原本看到的地方，不然一篇 68 張圖要重捲很久
    if (saved) return saved
    if (to.hash) return { el: to.hash, top: 72, behavior: 'smooth' }
    return { top: 0 }
  },
})
