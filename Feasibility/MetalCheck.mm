#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#include <cstdint>
#include <cstdio>

struct StockInput { int32_t source, destination, quantity, capacity; };
struct StockResult { int32_t accepted, source, destination; };

int main(int argc, const char *argv[]) {
    @autoreleasepool {
        if (argc != 2) return 2;
        id<MTLDevice> device = MTLCreateSystemDefaultDevice();
        if (!device) {
            puts("SKIP_RUNTIME_NO_METAL_DEVICE");
            return 77;
        }
        printf("macOS Metal device: %s\n", device.name.UTF8String);
        NSError *error = nil;
        NSURL *libraryURL = [NSURL fileURLWithPath:[NSString stringWithUTF8String:argv[1]]];
        id<MTLLibrary> library = [device newLibraryWithURL:libraryURL error:&error];
        id<MTLFunction> function = [library newFunctionWithName:@"stock_moves"];
        if (!library || !function) {
            fprintf(stderr, "Metal library load failed: %s\n", error.localizedDescription.UTF8String);
            return 3;
        }
        id<MTLComputePipelineState> pipeline = [device newComputePipelineStateWithFunction:function error:&error];
        if (!pipeline) {
            fprintf(stderr, "Pipeline creation failed: %s\n", error.localizedDescription.UTF8String);
            return 4;
        }
        const StockInput cases[] = {{5,2,2,4}, {5,3,2,4}, {0,1,3,5}, {2,0,0,5}, {1,-1,1,5}};
        const StockResult expected[] = {{1,3,4}, {0,5,3}, {0,0,1}, {0,2,0}, {0,1,-1}};
        uint32_t count = sizeof(cases) / sizeof(cases[0]);
        id<MTLBuffer> inputs = [device newBufferWithBytes:cases length:sizeof(cases) options:MTLResourceStorageModeShared];
        id<MTLBuffer> output = [device newBufferWithLength:sizeof(expected) options:MTLResourceStorageModeShared];
        id<MTLCommandQueue> queue = [device newCommandQueue];
        id<MTLCommandBuffer> work = [queue commandBuffer];
        id<MTLComputeCommandEncoder> encoder = [work computeCommandEncoder];
        if (!inputs || !output || !encoder) return 5;
        [encoder setComputePipelineState:pipeline];
        [encoder setBuffer:inputs offset:0 atIndex:0];
        [encoder setBuffer:output offset:0 atIndex:1];
        [encoder setBytes:&count length:sizeof(count) atIndex:2];
        [encoder dispatchThreadgroups:MTLSizeMake(1,1,1)
               threadsPerThreadgroup:MTLSizeMake(pipeline.threadExecutionWidth,1,1)];
        [encoder endEncoding];
        [work commit];
        [work waitUntilCompleted];
        if (work.status != MTLCommandBufferStatusCompleted) {
            fprintf(stderr, "Metal execution failed: %s\n", work.error.localizedDescription.UTF8String);
            return 6;
        }
        const auto *actual = static_cast<const StockResult *>(output.contents);
        for (uint32_t i = 0; i < count; ++i) {
            if (actual[i].accepted != expected[i].accepted || actual[i].source != expected[i].source
                    || actual[i].destination != expected[i].destination) return 7;
        }
        printf("macOS Metal compute verified on %u cases\n", count);
        return 0;
    }
}
