# 0.2.0 圆拱版

capsule-dry.png 为确认的太空舱轻磨损图制作的透明空箱底图。旧版 approved.png 和 scml 保留作历史参考。运行时只用 anim/assets 下的原生资源。

构建依赖 Node.js 与 @resvg/resvg-js 2.6.2、Python 3 和 Pillow、kanimal-cli。确保 Node 能解析该依赖，运行 python tools/build-anims.py --kanimal <编译器路径>。脚本调用 capsule.cjs 生成独立图层并在 capsule-scml 生成 SCML，离线预览位于 dist/capsule。tools/verify-package.py 接受最终 zip 文件路径。

实机重点核对 2×3 正反摆放、角色坐姿、洗手对位、0/9.9/10/24 kg、过滤与洗手重叠、断电和读档。预览为图层合成，无角色和游戏光照。
