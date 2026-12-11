// A PostProcess render pass: binding 0 the input picture (sampled), binding 1 the output (rgba8
// storage image of the output size), push constants the sizes, frame and time, then the pass's own: here the darkening.
// Every other output row is darkened, at the picture's displayed size.
struct Constants
{
    uint inputWidth;
    uint inputHeight;
    uint outputWidth;
    uint outputHeight;
    uint frame;
    float seconds;
    float darkening;
};

[[vk::push_constant]] ConstantBuffer<Constants> pass;
[[vk::binding(0)]] Sampler2D<float4> picture;
[[vk::binding(1)]] [[vk::image_format("rgba8")]] RWTexture2D<float4> output;

[shader("compute")]
[numthreads(8, 8, 1)]
void main(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= pass.outputWidth || id.y >= pass.outputHeight)
        return;
    float2 uv = (float2(id.xy) + 0.5) / float2(pass.outputWidth, pass.outputHeight);
    float4 colour = picture.SampleLevel(uv, 0);
    float scale = (id.y & 1u) == 1u ? 1.0 - pass.darkening : 1.0;
    output[id.xy] = float4(colour.rgb * scale, 1.0);
}
