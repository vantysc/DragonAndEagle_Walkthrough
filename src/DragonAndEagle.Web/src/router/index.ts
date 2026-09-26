import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import HomeView from '@/views/HomeView.vue'

export const routes: RouteRecordRaw[] = [
  {
    path: '/',
    name: 'home',
    // 六個連結而已，沒必要延後載入
    component: HomeView,
  },
  {
    path: '/articles',
    name: 'articles',
    component: () => import('@/views/ArticleListView.vue'),
  },
  {
    path: '/plan',
    name: 'plan',
    component: () => import('@/views/PlanView.vue'),
  },
  {
    path: '/wuxue',
    name: 'wuxue',
    component: () => import('@/views/WuxueListView.vue'),
  },
  {
    path: '/companions',
    name: 'companions',
    component: () => import('@/views/CompanionListView.vue'),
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

    // 帶著 ?q= 進來的那一頁自己會捲到命中處（見 keepInView），這裡讓開。
    // 不讓開的話會有兩種壞法：落地時被拉回頂端，以及在 /search 打字時每個字都彈一次。
    if (to.query.q) return false

    if (to.hash) return { el: to.hash, top: 72, behavior: 'smooth' }
    return { top: 0 }
  },
})
