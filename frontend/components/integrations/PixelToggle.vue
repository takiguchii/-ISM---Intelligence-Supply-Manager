<script setup lang="ts">
const props = withDefaults(defineProps<{
  modelValue: boolean;
  label: string;
  disabled?: boolean;
  busy?: boolean;
}>(), { disabled: false, busy: false });

const emit = defineEmits<{ "update:modelValue": [value: boolean] }>();
</script>

<template>
  <button
    type="button"
    role="switch"
    :aria-checked="modelValue"
    :aria-label="label"
    :disabled="disabled || busy"
    :aria-busy="busy"
    class="pixel-toggle-label"
    :class="{ 'is-on': modelValue, 'is-disabled': disabled || busy }"
    @click.stop.prevent="emit('update:modelValue', !modelValue)"
    @keydown.stop
  >
    <span class="pixel-toggle-track" aria-hidden="true">
      <span class="indicator-wrapper indicator-on-wrap"><svg viewBox="0 0 8 8" fill="currentColor"><path d="M1 4h2v2H1zm1 1h2v2H2zm1 1h2v2H3zm1-2h2v3H4zm1-2h2v3H5zm1-2h2v3H6z" /></svg></span>
      <span class="indicator-wrapper indicator-off-wrap"><svg viewBox="0 0 8 8" fill="currentColor"><path d="M3 3h2v2H3zM2 2h2v2H2zM1 1h2v2H1zM4 2h2v2H4zM5 1h2v2H5zM2 4h2v2H2zM1 5h2v2H1zM4 4h2v2H4zM5 5h2v2H5z" /></svg></span>
      <span class="pixel-coin-thumb">
        <svg v-if="!modelValue" viewBox="0 0 16 16" fill="currentColor" class="face-svg"><path d="M3 2h3v1H3zm7 1h3V2h-3zM4 4h2v3H4zm6 0h2v3h-2zM3 11h2v2H3zm8 0h2v2h-2zm-6-2h6v2H5z" /></svg>
        <svg v-else viewBox="0 0 16 16" fill="currentColor" class="face-svg"><path d="M3 2h3v1H3zm7 0h3v1h-3zM4 4h2v3H4zm6 0h2v3h-2zM3 9h2v2H3zm8 0h2v2h-2zm-6 2h6v2H5z" /></svg>
      </span>
    </span>
    <span class="sr-only">{{ modelValue ? "Ativada" : "Desativada" }}{{ busy ? " — atualizando" : "" }}</span>
  </button>
</template>

<style scoped>
.pixel-toggle-label { display: inline-flex; padding: 3px; border: 0; background: transparent; cursor: pointer; user-select: none; font-size: 8px; touch-action: manipulation; }
.pixel-toggle-label:focus-visible { outline: 2px solid #818cf8; outline-offset: 3px; border-radius: 999px; }
.pixel-toggle-track { width: 6em; height: 3.2em; border-radius: 3em; background: #0e0f12; border: 4px solid #27272a; box-shadow: inset 0 3px 7px #000a, 0 4px 12px #0003; position: relative; transition: background .35s ease, border-color .35s ease; }
.indicator-wrapper { position: absolute; top: 50%; width: .85em; height: .85em; display: flex; justify-content: center; align-items: center; pointer-events: none; transition: all .45s cubic-bezier(.34,1.56,.64,1); }
.indicator-wrapper svg { width: 100%; height: 100%; }
.indicator-on-wrap { left: .9em; color: #00ffaa; opacity: .12; transform: translateY(-50%) scale(.8); }
.indicator-off-wrap { right: .9em; color: #ff007f; opacity: .7; transform: translateY(-50%) scale(1.1); filter: drop-shadow(0 0 3px #ff007f66); }
.pixel-coin-thumb { width: 2.45em; height: 2.45em; border-radius: 50%; background: #ff007f; border: 3px solid #27272a; position: absolute; top: .12em; left: .12em; box-shadow: inset 0 2px 0 #ffffff4a, inset 0 -2px 0 #0004, 0 2px 6px #0007, 0 0 10px #ff007f55; display: flex; justify-content: center; align-items: center; overflow: hidden; transition: transform .45s cubic-bezier(.34,1.56,.64,1), background .35s ease, box-shadow .35s ease; }
.pixel-coin-thumb::after { content: ""; position: absolute; inset: 0 auto 0 -130%; width: 60%; background: linear-gradient(90deg, transparent, #ffffff55, transparent); transform: skewX(-25deg); transition: left .45s cubic-bezier(.34,1.56,.64,1); }
.face-svg { width: 1.35em; height: 1.35em; color: #16171d; z-index: 1; }
.is-on .pixel-toggle-track { background: #0b120f; border-color: #202a24; }
.is-on .indicator-on-wrap { opacity: .85; transform: translateY(-50%) scale(1.12) rotate(5deg); filter: drop-shadow(0 0 4px #00ffaa80); }
.is-on .indicator-off-wrap { opacity: .1; transform: translateY(-50%) scale(.8) rotate(-5deg); filter: none; }
.is-on .pixel-coin-thumb { transform: translate3d(2.83em,0,0) rotate(360deg); background: #00ffaa; box-shadow: inset 0 2px 0 #ffffff55, inset 0 -2px 0 #0003, 0 2px 6px #0007, 0 0 12px #00ffaa80; }
.is-on .pixel-coin-thumb::after { left: 130%; }
.pixel-toggle-label:hover:not(.is-disabled) .pixel-coin-thumb { transform: translate3d(0,0,0) rotate(0) scale(1.06); }
.pixel-toggle-label.is-on:hover:not(.is-disabled) .pixel-coin-thumb { transform: translate3d(2.83em,0,0) rotate(360deg) scale(1.06); }
.pixel-toggle-label:active:not(.is-disabled) .pixel-coin-thumb { transform: translate3d(0,0,0) rotate(0) scale(.92); }
.pixel-toggle-label.is-on:active:not(.is-disabled) .pixel-coin-thumb { transform: translate3d(2.83em,0,0) rotate(360deg) scale(.92); }
.is-disabled { cursor: not-allowed; opacity: .48; }
@media (prefers-reduced-motion: reduce) { *, *::before, *::after { transition-duration: .01ms !important; } }
</style>
