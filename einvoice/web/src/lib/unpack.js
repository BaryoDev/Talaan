// Reverses src/build/pack-rules.cjs: every number is the place of a text in the list.
self.unpackRules = function ({ texts, rules }) {
  const restore = (value) => {
    if (typeof value === "number") return texts[value];
    if (value && typeof value === "object") for (const key in value) value[key] = restore(value[key]);
    return value;
  };
  return restore(rules);
};
