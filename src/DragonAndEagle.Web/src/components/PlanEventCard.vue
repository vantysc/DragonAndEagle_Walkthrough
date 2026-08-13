<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { GuideEvent, PlanPlacement, RequirementOutcome } from '@/api/plan'

const props = defineProps<{
  event: GuideEvent
  /** 錯過警告那兩張清單只給事件、不判條件，所以是選填的。 */
  requirements?: RequirementOutcome
  /** 同上，只有從待辦與等候區來的卡片才有。 */
  placement?: PlanPlacement
  completed: boolean
  /** 事件 id → 標題。選項說「選了就做不到 a05-55」時要顯示得出那是什麼。 */
  titles?: Record<string, string>
}>()

/** 查不到就退回顯示 id——寧可難看，也比整條訊息消失好。 */
const titleOf = (id: string) => props.titles?.[id] ?? id

const emit = defineEmits<{ toggle: [] }>()

const sign = (n: number) => (n > 0 ? `+${n}` : String(n))
</script>

<template>
  <article class="event" :class="{ 'event-missable': event.missable }">
    <div class="event-top">
      <input
        class="event-check"
        type="checkbox"
        :checked="completed"
        :aria-label="`標記完成：${event.title}`"
        @change="emit('toggle')"
      />

      <div>
        <h3 class="event-title">{{ event.title }}</h3>
        <p class="event-where">
          {{ [event.region, event.location].filter(Boolean).join('・') }}
        </p>
      </div>

      <RouterLink
        class="event-source"
        :to="{ name: 'article', params: { number: event.article } }"
      >
        第 {{ event.article }} 篇
      </RouterLink>
    </div>

    <ul class="tags">
      <!-- 走過頭的地方條件終於湊齊了。玩家自己不會記得，所以要講得比什麼都大聲 -->
      <li v-if="placement === 'Revisit'" class="tag tag-good">條件到了，可以回頭做了</li>
      <li v-if="event.missable" class="tag tag-danger">錯過就沒了</li>
      <li v-if="event.kind === '決策'" class="tag tag-kind">重大抉擇</li>
      <li v-if="event.moralityAfter !== null" class="tag">做完道德 {{ event.moralityAfter }}</li>
      <li v-if="event.requiresNewGamePlus" class="tag">二周目以上</li>
      <li v-if="event.originExclusive" class="tag">限「{{ event.originExclusive }}」</li>
      <li v-for="route in event.routes" :key="route" class="tag">{{ route }}</li>
    </ul>

    <p v-if="event.warning" class="event-warning">{{ event.warning }}</p>

    <!-- 訊息是後端算好的（「需要 輕功≥30，目前 12（差 18）」），前端只負責上色 -->
    <ul v-if="requirements?.checks.length" class="checks">
      <li v-for="check in requirements.checks" :key="check.requirement.stat" :class="`check-${check.status}`">
        {{ check.message }}
      </li>
    </ul>

    <details v-if="event.note || event.choices.length" class="event-more">
      <summary>怎麼做{{ event.choices.length ? `・${event.choices.length} 個選項` : '' }}</summary>

      <p v-if="event.note" class="event-note">{{ event.note }}</p>

      <ul v-if="event.choices.length" class="choices">
        <li
          v-for="(choice, i) in event.choices"
          :key="i"
          :class="{ 'choice-recommended': choice.recommended }"
        >
          <div class="choice-head">
            <span class="choice-text">{{ choice.text }}</span>
            <span v-if="choice.recommended" class="tag tag-good">攻略選這個</span>
            <span v-if="choice.route" class="tag tag-route">走 {{ choice.route }}</span>
            <span v-for="(delta, stat) in choice.effects" :key="stat" class="tag">
              {{ stat }} {{ sign(delta) }}
            </span>
            <span v-for="opened in choice.unlocks" :key="opened" class="tag tag-good">
              開 {{ opened }}
            </span>
            <span v-for="shut in choice.locks" :key="shut" class="tag tag-danger">
              鎖 {{ shut }}
            </span>
            <span v-for="id in choice.locksEvents" :key="id" class="tag tag-danger">
              做不到「{{ titleOf(id) }}」
            </span>
          </div>

          <!-- 後端不記玩家選了哪一個，所以選完得自己回存檔設定勾，待辦才會跟著分岔 -->
          <p v-if="choice.route" class="choice-route">
            這個選擇決定路線：選了就走「{{ choice.route }}」，記得回上面的存檔設定勾起來。
          </p>

          <p v-if="choice.note" class="choice-note">{{ choice.note }}</p>
        </li>
      </ul>
    </details>
  </article>
</template>
