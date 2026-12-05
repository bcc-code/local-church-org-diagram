import { describe, expect, it } from "vitest";
import { fileNameFromDisposition } from "./useApi";

describe("fileNameFromDisposition", () => {
  it("prefers the UTF-8 filename*", () => {
    expect(
      fileNameFromDisposition(
        "attachment; filename=Ungdom_r_d.xlsx; filename*=UTF-8''Ungdom%20r%C3%A5d.xlsx"
      )
    ).toBe("Ungdom råd.xlsx");
  });

  it("falls back to a quoted or plain filename", () => {
    expect(fileNameFromDisposition('attachment; filename="Styre.xlsx"')).toBe("Styre.xlsx");
    expect(fileNameFromDisposition("attachment; filename=Styre.xlsx")).toBe("Styre.xlsx");
  });

  it("is null without a header or file name", () => {
    expect(fileNameFromDisposition(null)).toBeNull();
    expect(fileNameFromDisposition("attachment")).toBeNull();
  });
});
