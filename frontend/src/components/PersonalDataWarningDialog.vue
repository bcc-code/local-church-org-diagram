<template>
  <Dialog v-model:open="isOpen">
    <DialogContent class="max-w-md bg-neutral-0 border-neutral-200">
      <DialogHeader>
        <DialogTitle class="flex items-start gap-3 text-heading-lg text-neutral-900">
          <WarningIcon
            class="w-6 h-6 mt-1 shrink-0"
            aria-hidden="true"
          />
          <span>{{ TEXTS.PERSONAL_DATA_WARNING.TITLE }}</span>
        </DialogTitle>
        <DialogDescription class="text-body-sm text-neutral-700 pt-2">
          {{ TEXTS.PERSONAL_DATA_WARNING.BODY }}
        </DialogDescription>
      </DialogHeader>
      <DialogFooter class="gap-2 sm:gap-0">
        <Button
          variant="secondary"
          @click="close"
        >
          {{ TEXTS.PERSONAL_DATA_WARNING.CANCEL }}
        </Button>
        <Button @click="handleConfirm">
          {{ TEXTS.PERSONAL_DATA_WARNING.CONFIRM }}
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>

<script lang="ts" setup>
// Asks for confirmation before downloading a file with personal data (GDPR)
import { ref } from 'vue';
import { WarningIcon } from '@bcc-code/icons-vue';
import Button from '@/components/ui/button/Button.vue';
import Dialog from '@/components/ui/dialog/Dialog.vue';
import DialogContent from '@/components/ui/dialog/DialogContent.vue';
import DialogDescription from '@/components/ui/dialog/DialogDescription.vue';
import DialogFooter from '@/components/ui/dialog/DialogFooter.vue';
import DialogHeader from '@/components/ui/dialog/DialogHeader.vue';
import DialogTitle from '@/components/ui/dialog/DialogTitle.vue';
import { TEXTS } from '@/constants';

const emit = defineEmits<{ confirm: [] }>();

const isOpen = ref(false);

const open = () => {
    isOpen.value = true;
};

const close = () => {
    isOpen.value = false;
};

const handleConfirm = () => {
    close();
    emit('confirm');
};

defineExpose({ open, close });
</script>
