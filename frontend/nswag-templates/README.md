# NSwag template overrides

`nswag.json` points `templateDirectory` here; a file overrides NSwag's built-in template of the same name.

- `File.liquid` – NSwag 14.8's own, with one change: `FileResponse.fileName` and `headers` are `… | undefined`, as the
  generated code assigns them, so file downloads (e.g. `exportGroupTree`) type-check with `exactOptionalPropertyTypes`.
  When upgrading NSwag, take its new `File.liquid` and make the same change.
