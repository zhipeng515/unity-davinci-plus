#if UNITY_WEBGL

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine.Events;

namespace Nexzones.Cache
{

public class WebGLCacheManager : BaseCacheManager
{
    public WebGLCacheManager(string storyId) : base($"/_cache_/{storyId}/") 
    {
        // Uncomment if necessary for IndexedDB
        // WebFileSystemHelper.instance.IsPathExists(filePath, (exist) => { });
    }

    protected override void LoadCacheExpiry()
    {
        WebFileSystemHelper.instance.ReadData(expiryFilePath, (json) =>
        {
            if (!string.IsNullOrEmpty(json))
            {
                DeserializeExpiry(json);
            }
        });
    }

    protected override void SaveJsonToExpiryFile(string json)
    {
        WebFileSystemHelper.instance.WriteData(expiryFilePath, json, (data) => { });
    }

    public override void FindCache(string url, Action<bool, string> callback)
    {
        // 🔴 按 **URL** 问该不该缓存,不是问一个全局布尔值(GitHub #27, 2026-12-10)。
        // 全局开关的判据是「素材源在不在本机」,而字体包不走素材源(永远是
        // fontHost=全球 CDN)—— 桌面预览里开关恒 false,于是上层按 URL 放行的
        // 字体包在这里被一句不写就挡掉:存=空转、查=答"不存在",与"真的没
        // 缓存过"长得一模一样。表现是每开一次预览重下 24.6MB、等 1421 秒。
        if (!CacheableUrl(url))
        {
            callback?.Invoke(false, null);
            return;
        }

        (var md5Name, var uniqueHash) = UrlToCacheFile(url);

        // Check for expiration
        if (cacheExpiry.TryGetValue(md5Name, out DateTime expiryDate))
        {
            if (DateTime.UtcNow > expiryDate)
            {
                // Cache expired, remove the entry
                cacheExpiry.Remove(md5Name);
                SaveCacheExpiry();
                callback?.Invoke(false, uniqueHash);
                return;
            }
        }

        WebFileSystemHelper.instance.FindData(uniqueHash, (exist) =>
        {
            callback?.Invoke(exist, uniqueHash);
        });
    }

    public override void LoadCache(string cacheFile, Action<string> callback)
    {
        // LoadCache 手里只有 cacheFile(没有 url),而它只在 FindCache 答"有"之后
        // 才会被调到 —— 这里再关一道门就是"找到了却拒绝读",静默回调 null。
        // 该不该缓存已经在 FindCache/SaveCache 按 URL 判过了。
        WebFileSystemHelper.instance.ReadData(cacheFile, (content) =>
        {
            callback?.Invoke(content);
        });
    }

    public override void LoadCache(string cacheFile, Action<byte[]> callback)
    {
        // LoadCache 手里只有 cacheFile(没有 url),而它只在 FindCache 答"有"之后
        // 才会被调到 —— 这里再关一道门就是"找到了却拒绝读",静默回调 null。
        // 该不该缓存已经在 FindCache/SaveCache 按 URL 判过了。
        WebFileSystemHelper.instance.ReadData(cacheFile, (content) =>
        {
            callback?.Invoke(content);
        });
    }

    public override void SaveCache(string url, byte[] content, Action callback = null, int contentOffset = 0, int contentLength = -1, int expires = int.MaxValue)
    {
        // 🔴 按 **URL** 问该不该缓存,不是问一个全局布尔值(GitHub #27, 2026-12-10)。
        // 全局开关的判据是「素材源在不在本机」,而字体包不走素材源(永远是
        // fontHost=全球 CDN)—— 桌面预览里开关恒 false,于是上层按 URL 放行的
        // 字体包在这里被一句不写就挡掉:存=空转、查=答"不存在",与"真的没
        // 缓存过"长得一模一样。表现是每开一次预览重下 24.6MB、等 1421 秒。
        if (!CacheableUrl(url))
        {
            callback?.Invoke();
            return;
        }

        (var md5Name, var uniqueHash) = UrlToCacheFile(url);

        WebFileSystemHelper.instance.WriteData(uniqueHash, content, (data) =>
        {
            SetCacheExpiry(md5Name, expires);
            callback?.Invoke();
        }, contentOffset, contentLength);
    }

    public override void SaveCache(string url, string content, Action callback = null, int expires = int.MaxValue)
    {
        // 🔴 按 **URL** 问该不该缓存,不是问一个全局布尔值(GitHub #27, 2026-12-10)。
        // 全局开关的判据是「素材源在不在本机」,而字体包不走素材源(永远是
        // fontHost=全球 CDN)—— 桌面预览里开关恒 false,于是上层按 URL 放行的
        // 字体包在这里被一句不写就挡掉:存=空转、查=答"不存在",与"真的没
        // 缓存过"长得一模一样。表现是每开一次预览重下 24.6MB、等 1421 秒。
        if (!CacheableUrl(url))
        {
            callback?.Invoke();
            return;
        }

        (var md5Name, var uniqueHash) = UrlToCacheFile(url);

        WebFileSystemHelper.instance.WriteData(uniqueHash, content, (data) =>
        {
            SetCacheExpiry(md5Name, expires);
            callback?.Invoke();
        });
    }

    public override void RemoveCache(string url)
    {
        // 🔴 按 **URL** 问该不该缓存,不是问一个全局布尔值(GitHub #27, 2026-12-10)。
        // 全局开关的判据是「素材源在不在本机」,而字体包不走素材源(永远是
        // fontHost=全球 CDN)—— 桌面预览里开关恒 false,于是上层按 URL 放行的
        // 字体包在这里被一句不写就挡掉:存=空转、查=答"不存在",与"真的没
        // 缓存过"长得一模一样。表现是每开一次预览重下 24.6MB、等 1421 秒。
        if (!CacheableUrl(url))
        {
            return;
        }

        (var md5Name, var uniqueHash) = UrlToCacheFile(url);

        WebFileSystemHelper.instance.DeleteData(uniqueHash, (success) => { });

        cacheExpiry.Remove(md5Name);
        SaveCacheExpiry();
    }

    public override void ClearAllCachedFiles(UnityAction callback = null)
    {
        int totalCount = cacheExpiry.Count;
        int deleteCount = 0;
        foreach (var kvp in cacheExpiry)
        {
            var uniqueHash = kvp.Key; // 获取缓存的唯一哈希
            WebFileSystemHelper.instance.DeleteData(uniqueHash, (success) => {
                // 删除一个缓存数据后计数
                deleteCount++;

                // 当所有数据都删除完毕时执行后续操作
                if (deleteCount == totalCount)
                {
                    // 清空缓存和过期信息
                    cacheExpiry.Clear();
                    SaveCacheExpiry();

                    // 执行刷新操作
                    callback?.Invoke();
                }
            });
        }
    }
}
}
#endif
