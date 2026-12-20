// The pack decoder owns CPU images. The renderer owns immutable GPU copies.
// Slot zero is a valid descriptor for batches using only the native VRAM.
#include "gpu_hd_textures.h"
#define UNITY_HD_MAX 512
typedef struct {
    uint64_t generation,key;
    VkImage img;
    VkDeviceMemory mem;
    VkImageView view;
    VkDescriptorSet set;
} UnityHD;
static UnityHD hd[UNITY_HD_MAX+1];
static unsigned hd_count, hd_batch;
static int hd_rect[4],hd_mode;
static size_t hd_bytes;

static void hd_clear(void) {
    for(unsigned i=1;i<=hd_count;i++)
        release_image(&hd[i].img,&hd[i].mem,&hd[i].view);
    hd_count=hd_batch=hd_bytes=hd_mode=0;
}
static int hd_descriptor(unsigned i,VkImageView view) {
    if (!hd[i].set) {
        VkDescriptorSetAllocateInfo ai={VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO};
        ai.descriptorPool=s_dpool;
        ai.descriptorSetCount=1;
        ai.pSetLayouts=&s_dsl_blit;
        if (p_vkAllocateDescriptorSets(s_dev,&ai,&hd[i].set)!=VK_SUCCESS) return 0;
    }
    VkDescriptorImageInfo info={s_samp,view,VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL};
    VkWriteDescriptorSet wr={VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET};
    wr.dstSet=hd[i].set; wr.descriptorCount=1;
    wr.descriptorType=VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER; wr.pImageInfo=&info;
    p_vkUpdateDescriptorSets(s_dev,1,&wr,0,NULL);
    return 1;
}
static unsigned hd_upload(const GpuHdTextureImage *a) {
    for(unsigned i=1;i<=hd_count;i++)
        if(hd[i].key==a->cache_key && hd[i].generation==a->generation) return i;
    size_t bytes=(size_t)a->width*a->height*4;
    if (!a->rgba || !bytes || bytes>128u*1024*1024 || !a->source_width || !a->source_height) return 0;
    if (hd_count>=UNITY_HD_MAX || hd_bytes+bytes>256u*1024*1024) {
        flush_tex_batch(); gpu_sync(); hd_clear();
    }
    unsigned i=hd_count+1;
    UnityHD *t=hd+i;
    if (!make_image(VK_FORMAT_R8G8B8A8_UNORM,a->width,a->height,
        VK_IMAGE_USAGE_SAMPLED_BIT|VK_IMAGE_USAGE_TRANSFER_DST_BIT,VK_IMAGE_ASPECT_COLOR_BIT,
        &t->img,&t->mem,&t->view)) return 0;
    VkBuffer b; VkDeviceMemory m; void* map;
    if (!hd_descriptor(i,t->view) || !make_staging(bytes,&b,&m,&map)) {
        release_image(&t->img,&t->mem,&t->view);
        return 0;
    }
    for(unsigned y=0;y<a->height;y++)
        memcpy((uint8_t*)map+(size_t)y*a->width*4,a->rgba+(size_t)y*a->stride,a->width*4);
    VkCommandBuffer cb=begin_oneshot();
    VkImageLayout layout=VK_IMAGE_LAYOUT_UNDEFINED;
    img_to(cb,t->img,&layout,VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL);
    VkBufferImageCopy region={0};
    region.imageSubresource.aspectMask=VK_IMAGE_ASPECT_COLOR_BIT;
    region.imageSubresource.layerCount=1;
    region.imageExtent=(VkExtent3D){a->width,a->height,1};
    p_vkCmdCopyBufferToImage(cb,b,t->img,layout,1,&region);
    img_to(cb,t->img,&layout,VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL);
    end_oneshot(cb);
    defer_staging(b,m);
    t->generation=a->generation; t->key=a->cache_key;
    hd_bytes+=bytes;
    if (!hd_count) fprintf(stdout,"AC1Unity: Vulkan HD replacement uploaded %ux%u\n",a->width,a->height);
    return ++hd_count;
}
static void hd_select(uint16_t page,uint16_t cx,uint16_t cy,const int *limits,int semi) {
    GpuHdTextureImage a={0};
    unsigned i=0;
    if (gpu_hd_textures_replacements_enabled() &&
        gpu_hd_textures_acquire_draw(page,cx,cy,limits,
            s_tw_mask_x|(s_tw_mask_y<<5)|(s_tw_off_x<<10)|(s_tw_off_y<<15),semi>=0,&a)) {
        i=hd_upload(&a);
        if (i) gpu_hd_textures_note_applied();
    }
    int rect[]={a.origin_u,a.origin_v,(int)a.source_width,(int)a.source_height};
    if (hd_batch!=i || (i && (hd_mode!=a.alpha_mode || memcmp(rect,hd_rect,sizeof rect)))) {
        flush_tex_batch();
        hd_batch=i; hd_mode=i?a.alpha_mode:0;
        memcpy(hd_rect,rect,sizeof rect);
    }
    if(a.lease) gpu_hd_textures_release_image(&a);
}
