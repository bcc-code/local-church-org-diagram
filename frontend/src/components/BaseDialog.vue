<template>
  <Dialog v-model:open="isOpen">
    <DialogContent :class="`max-h-[90svh] bg-neutral-0 border-neutral-200`">
      <!--
        One row, so header actions line up with the close button (same height, h-8). Close comes first in the DOM, so
        it gets the focus when the dialog opens, and is shown last (flex-row-reverse). It's styled as the BCC design
        system's dialog close (PrimeVue Dialog's round, transparent, neutral icon button).
      -->
      <div class="absolute right-3 top-3 flex flex-row-reverse items-center gap-2">
        <DialogClose as-child>
          <Button
            size="icon"
            variant="ghost"
            class="h-8 w-8 rounded-full text-neutral-600 hover:text-neutral-900"
            :aria-label="TEXTS.CLOSE"
          >
            <CloseIcon class="w-5 h-5" />
          </Button>
        </DialogClose>
        <slot name="header-actions" />
      </div>
      <DialogHeader :class="$slots['header-actions'] ? 'pr-40' : ''">
        <DialogTitle class="text-heading-lg text-neutral-900">
          {{ title }}
        </DialogTitle>
        <DialogDescription class="text-body-sm text-neutral-600">
          {{ description }}
        </DialogDescription>
      </DialogHeader>

      <div :class="`max-h-[80svh] w-full overflow space-y-2 py-2`">
        <slot />
      </div>
    </DialogContent>
  </Dialog>
</template>

<script lang="ts" setup>
import { ref } from 'vue';
import Button from '@/components/ui/button/Button.vue';
import { CloseIcon } from '@bcc-code/icons-vue';
import Dialog from '@/components/ui/dialog/Dialog.vue';
import DialogContent from '@/components/ui/dialog/DialogContent.vue';
import DialogHeader from '@/components/ui/dialog/DialogHeader.vue';
import DialogTitle from '@/components/ui/dialog/DialogTitle.vue';
import DialogDescription from '@/components/ui/dialog/DialogDescription.vue';
import DialogClose from '@/components/ui/dialog/DialogClose.vue';
import type { DialogProps } from '@/types';
import { TEXTS } from '@/constants';

defineProps<DialogProps>();

const isOpen = ref(false);

const open = () => {
    isOpen.value = true;
};

const close = () => {
    isOpen.value = false;
};

defineExpose({
    open,
    close
});
</script>