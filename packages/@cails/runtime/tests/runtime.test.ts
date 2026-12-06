import { describe, expect, test } from "bun:test";
import {
  CAILS_RUNTIME_VERSION,
  CailsError,
  decodeEnvelope,
  encodeEnvelope,
  isCailsError,
  type WireEnvelope,
} from "../src/index.ts";

describe("@cails/runtime foundation", () => {
  test("exports semantic version", () => {
    expect(CAILS_RUNTIME_VERSION).toBe("0.1.0");
  });

  test("constructs and discriminates CailsError", () => {
    const err = new CailsError({
      code: "EMPTY_NAME",
      msg: "Name is required.",
      type: "CailsException",
      details: { field: "name" },
    });

    expect(err).toBeInstanceOf(Error);
    expect(err).toBeInstanceOf(CailsError);
    expect(isCailsError(err)).toBe(true);
    expect(isCailsError(err, "EMPTY_NAME")).toBe(true);
    expect(isCailsError(err, "OTHER")).toBe(false);
    expect(isCailsError(new Error("plain"))).toBe(false);
  });

  test("encodes and decodes WireEnvelope v1 frames", () => {
    const frame: WireEnvelope = {
      v: 1,
      t: "call",
      id: "w1:1",
      svc: "GreetService",
      fn: "GreetAsync",
      args: [{ name: "Ada" }],
    };

    const json = encodeEnvelope(frame);
    const decoded = decodeEnvelope(json);
    expect(decoded).toEqual(frame);
  });

  test("rejects malformed frames with INVALID_FRAME CailsError", () => {
    expect(() => decodeEnvelope("{}")).toThrow(CailsError);
  });
});
