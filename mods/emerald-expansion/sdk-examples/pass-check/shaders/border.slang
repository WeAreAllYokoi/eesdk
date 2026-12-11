// An Overlay render pass: the whole window picture in and out, with a 4-pixel border drawn in the
// colour the pass pushes (its own constants: red, green, blue as floats).
struct Constants
{
    uint inputWidth;
    uint inputHeight;
    uint outputWidth;
    uint outputHeight;
    uint frame;
    float seconds;
    float red;
    float green;
    float blue;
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
    bool edge = id.x < 4 || id.y < 4 || id.x >= pass.outputWidth - 4 || id.y >= pass.outputHeight - 4;
    float2 uv = (float2(id.xy) + 0.5) / float2(pass.outputWidth, pass.outputHeight);
    output[id.xy] = edge ? float4(pass.red, pass.green, pass.blue, 1.0) : float4(picture.SampleLevel(uv, 0).rgb, 1.0);
}
