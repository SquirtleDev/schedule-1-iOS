/* Compile a DXBC stage while preserving register indices in separate resource sets. */
#include <stdio.h>
#include <stdlib.h>
#include <vkd3d_shader.h>

int main(int argc, char **argv)
{
    if (argc != 3) {
        fputs("Usage: map_dxbc_registers input.dxbc output.spv\n", stderr);
        return 2;
    }
    FILE *input = fopen(argv[1], "rb");
    if (!input) {
        perror("Open DXBC");
        return 1;
    }
    if (fseek(input, 0, SEEK_END) != 0) {
        fclose(input);
        return 1;
    }
    long length = ftell(input);
    if (length < 32 || length > 16 * 1024 * 1024 || fseek(input, 0, SEEK_SET) != 0) {
        fclose(input);
        return 1;
    }
    void *bytes = malloc((size_t)length);
    if (!bytes || fread(bytes, 1, (size_t)length, input) != (size_t)length) {
        free(bytes);
        fclose(input);
        return 1;
    }
    fclose(input);

    struct vkd3d_shader_scan_descriptor_info scan = {
        .type = VKD3D_SHADER_STRUCTURE_TYPE_SCAN_DESCRIPTOR_INFO,
    };
    struct vkd3d_shader_compile_info info = {
        .type = VKD3D_SHADER_STRUCTURE_TYPE_COMPILE_INFO,
        .next = &scan,
        .source = {bytes, (size_t)length},
        .source_type = VKD3D_SHADER_SOURCE_DXBC_TPF,
        .target_type = VKD3D_SHADER_TARGET_SPIRV_BINARY,
        .log_level = VKD3D_SHADER_LOG_ERROR,
    };
    struct vkd3d_shader_code spirv = {0};
    struct vkd3d_shader_resource_binding *bindings = NULL;
    char *messages = NULL;
    int result = 1;
    if (vkd3d_shader_scan(&info, &messages) < 0)
        goto done;
    vkd3d_shader_free_messages(messages);
    messages = NULL;

    if (scan.descriptor_count) {
        bindings = calloc(scan.descriptor_count, sizeof(*bindings));
        if (!bindings)
            goto done;
    }
    for (unsigned int i = 0; i < scan.descriptor_count; ++i) {
        const struct vkd3d_shader_descriptor_info *descriptor = &scan.descriptors[i];
        if (descriptor->register_space || descriptor->count != 1) {
            fputs("Expected single-register DXBC descriptors in register space zero.\n", stderr);
            goto done;
        }
        bindings[i] = (struct vkd3d_shader_resource_binding) {
            .type = descriptor->type,
            .register_index = descriptor->register_index,
            .shader_visibility = VKD3D_SHADER_VISIBILITY_ALL,
            .flags = descriptor->resource_type == VKD3D_SHADER_RESOURCE_BUFFER
                ? VKD3D_SHADER_BINDING_FLAG_BUFFER : VKD3D_SHADER_BINDING_FLAG_IMAGE,
            .binding = {descriptor->type, descriptor->register_index, 1},
        };
    }
    struct vkd3d_shader_interface_info interface = {
        .type = VKD3D_SHADER_STRUCTURE_TYPE_INTERFACE_INFO,
        .bindings = bindings,
        .binding_count = scan.descriptor_count,
    };
    info.next = &interface;
    if (vkd3d_shader_compile(&info, &spirv, &messages) < 0)
        goto done;

    FILE *output = fopen(argv[2], "wb");
    if (!output) {
        perror("Open SPIR-V output");
        goto done;
    }
    size_t written = fwrite(spirv.code, 1, spirv.size, output);
    if (fclose(output) == 0 && written == spirv.size)
        result = 0;
done:
    if (messages && *messages)
        fputs(messages, stderr);
    vkd3d_shader_free_messages(messages);
    vkd3d_shader_free_shader_code(&spirv);
    vkd3d_shader_free_scan_descriptor_info(&scan);
    free(bindings);
    free(bytes);
    return result;
}
