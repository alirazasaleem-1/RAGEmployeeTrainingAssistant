let extractor, generator, pipelinePromise;
async function getPipeline() {
  if (!pipelinePromise) {
    pipelinePromise = import("https://cdn.jsdelivr.net/npm/@huggingface/transformers@3.8.1")
      .then(({ pipeline, env }) => {
        if (env.backends.onnx.wasm) env.backends.onnx.wasm.numThreads = 1;
        return pipeline;
      }).catch(e => { pipelinePromise = null; throw e; });
  }
  return pipelinePromise;
}
self.onmessage = async ({ data }) => {
  const { id, action, text } = data;
  try {
    if (action === "embed") {
      if (!extractor) {
        self.postMessage({ id, progress: "Downloading the embedding model on first use…" });
        const pipeline = await getPipeline();
        extractor = await pipeline("feature-extraction", "Xenova/all-MiniLM-L6-v2", { dtype: "q8", device: "wasm" });
      }
      const vector = await extractor(text, { pooling: "mean", normalize: true, truncation: true });
      self.postMessage({ id, value: Array.from(vector.data) });
    } else if (action === "answer") {
      if (!generator) {
        self.postMessage({ id, progress: "Downloading the answer model on first use…" });
        const pipeline = await getPipeline();
        generator = await pipeline("text2text-generation", "Xenova/flan-t5-small", { dtype: "q8", device: "wasm" });
      }
      const output = await generator(text, { max_new_tokens: 100, do_sample: false });
      self.postMessage({ id, value: output[0]?.generated_text || "" });
    }
  } catch (error) {
    self.postMessage({ id, error: String(error?.message || error) });
  }
};
